using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using RapidWiki.Application.Common.Authorization;
using RapidWiki.Application.Communication;
using RapidWiki.Application.CreateGmud;
using RapidWiki.Application.EnviarGmud;
using RapidWiki.Application.Interfaces;
using RapidWiki.Application.RegistrarValidacaoGmud;
using RapidWiki.Application.UpdateGmud;
using RapidWiki.Domain.Enums;
using RapidWiki.Domain.Gmuds;
using RapidWiki.Infrastructure.Communication;
using RapidWiki.Infrastructure.Persistence;
using RapidWiki.Infrastructure.Persistence.Repositories;
using RapidWiki.Infrastructure.Services;
using RapidWiki.Infrastructure.Services.PasswordRecovery;
using static RapidWiki.Tests.Gmuds.GmudFixture;

namespace RapidWiki.Tests.Gmuds;

public sealed class GmudEmailTests : IAsyncLifetime
{
    private const string EmailA = "validador-a@example.test";
    private const string EmailB = "validador-b@example.test";
    private const string Origem = "https://wiki.example.test";
    private static readonly Sessao SolicitanteAtual = new(Solicitante);
    private readonly GmudMySqlFixture _banco = new();

    public Task InitializeAsync() => _banco.InitializeAsync();
    public Task DisposeAsync() => _banco.DisposeAsync();

    [MySqlGmudFact]
    public async Task PrimeiroEnvioNotificaSomenteOsValidadoresComLinkEInformacoesDaGmud()
    {
        await using var produtor = _banco.AbrirContexto();
        await PrepararContasAsync(produtor);
        var repositorio = new GmudRepository(produtor);
        var usuarios = new UsuarioRepository(produtor);
        var dados = DadosDoisValidadores() with { Titulo = "Mudança <Centro>" };
        var rascunho = Formulario<CreateGmudRequest>(dados with { Titulo = "Rascunho" });
        var id = await new CreateGmudHandler(SolicitanteAtual, repositorio, usuarios).Handle(rascunho, default);
        var edicao = Formulario<UpdateGmudRequest>(dados) with { Id = id };
        await new UpdateGmudHandler(SolicitanteAtual, repositorio, usuarios).Handle(edicao, default);
        Assert.False(await produtor.Set<OutboxEvent>().AnyAsync());

        var envio = Envio(produtor);
        Assert.Equal(id, await envio.Handle(new(id), default));
        var atual = (await repositorio.GetCompletaAsync(id))!;
        Assert.Equal(StatusGmud.EmValidacao, atual.Status);
        Assert.NotNull(atual.Codigo);
        await Assert.ThrowsAsync<GmudOperacaoInvalidaException>(() => envio.Handle(new(id), default));

        var email = new SmtpSimulado();
        await using var consumidor = _banco.AbrirContexto();
        var processador = Processador(consumidor, email, new LogCapturado());
        var eventos = await consumidor.Set<OutboxEvent>().Where(item => item.ResourceId == id).ToListAsync();
        Assert.Equal(new Guid?[] { ValidadorA, ValidadorB }, eventos.Select(item => item.UserId).Order());
        Assert.All(eventos, item => Assert.True(item.Email && !item.Internal));
        await ProcessarAsync(processador);

        var link = $"{Origem}/gmuds/{id}";
        Assert.Equal(new[] { EmailA, EmailB }, email.Entregues.Select(item => item.Recipient).Order());
        Assert.All(email.Entregues, mensagem =>
        {
            Assert.Contains(atual.Codigo, mensagem.Subject);
            Assert.Contains(dados.Titulo, mensagem.Text);
            Assert.Contains("Solicitante: Solicitante", mensagem.Text);
            Assert.Contains("Status: validação pendente", mensagem.Text);
            Assert.Contains("19/12/2026 às 23:00", mensagem.Text);
            Assert.Contains(link, mensagem.Text);
            Assert.Contains($"href=\"{link}\"", mensagem.Html);
            Assert.Contains("&lt;Centro&gt;", mensagem.Html);
        });

        await ValidarAsync(produtor, id, ValidadorA, StatusValidacao.NaoDeAcordo, "Ajustar o plano");
        await envio.Handle(new(id), default);
        await ValidarAsync(produtor, id, ValidadorA, StatusValidacao.DeAcordo);
        await ValidarAsync(produtor, id, ValidadorB, StatusValidacao.DeAcordo);
        await new UpdateGmudHandler(SolicitanteAtual, repositorio, usuarios).Handle(
            edicao with { Titulo = "Mudança aprovada revisada" }, default);
        Assert.Equal(StatusGmud.EmValidacao, atual.Status);
        Assert.Equal(2, await consumidor.Set<OutboxEvent>().CountAsync(item => item.ResourceId == id));
        Assert.False(await processador.ExpandAsync(default));
        Assert.False(await processador.DeliverAsync(default));
    }

    [MySqlGmudFact]
    public async Task FalhaSmtpGeraLogEPreservaGmudEAEntregaDosDemaisValidadores()
    {
        await using var produtor = _banco.AbrirContexto();
        await PrepararContasAsync(produtor);
        var gmud = Nova(DadosDoisValidadores());
        produtor.Add(gmud);
        await produtor.SaveChangesAsync();
        Assert.Equal(gmud.Id, await Envio(produtor).Handle(new(gmud.Id), default));

        var email = new SmtpSimulado { Falha = EmailA };
        var log = new LogCapturado();
        await using var consumidor = _banco.AbrirContexto();
        var processador = Processador(consumidor, email, log);
        await ProcessarAsync(processador);

        Assert.Equal(EmailB, Assert.Single(email.Entregues).Recipient);
        var aviso = Assert.Single(log.Avisos);
        Assert.Contains(nameof(IOException), aviso);
        Assert.Contains("Tentativa 1", aviso);
        Assert.DoesNotContain(EmailA, aviso);
        var entrega = await consumidor.Set<CommunicationDelivery>().SingleAsync(item => item.UserId == ValidadorA);
        Assert.Contains(entrega.EventId.ToString(), aviso);
        Assert.Equal(DeliveryStatus.Pending, entrega.Status);
        Assert.Equal(1, entrega.Attempts);
        Assert.True(entrega.NextAttemptAt > DateTime.UtcNow);
        Assert.Equal(StatusGmud.EmValidacao, await consumidor.Gmuds.Where(item => item.Id == gmud.Id)
            .Select(item => item.Status).SingleAsync());

        entrega.NextAttemptAt = DateTime.UtcNow.AddMinutes(-1);
        await consumidor.SaveChangesAsync();
        email.Falha = null;
        await ProcessarAsync(processador);
        Assert.Equal(new[] { EmailA, EmailB }, email.Entregues.Select(item => item.Recipient).Order());
        Assert.Equal(DeliveryStatus.Delivered, entrega.Status);
        Assert.Equal(2, entrega.Attempts);
    }

    [MySqlGmudFact]
    public async Task RevogarConsultaAntesDaEntregaBloqueiaEmailMesmoComContaAtiva()
    {
        await using var produtor = _banco.AbrirContexto();
        await PrepararContasAsync(produtor);
        var gmud = Nova(DadosDoisValidadores());
        produtor.Add(gmud);
        await produtor.SaveChangesAsync();
        await Envio(produtor).Handle(new(gmud.Id), default);

        var email = new SmtpSimulado();
        await using var consumidor = _banco.AbrirContexto();
        var processador = Processador(consumidor, email, new LogCapturado());
        Assert.True(await processador.ExpandAsync(default));
        Assert.True(await processador.ExpandAsync(default));

        var perfil = await produtor.UserRoles.SingleAsync(item => item.UserId == ValidadorA);
        var consulta = await produtor.RoleClaims.SingleAsync(item =>
            item.RoleId == perfil.RoleId && item.ClaimValue == Permissions.Gmuds.Consultar);
        produtor.RoleClaims.Remove(consulta);
        await produtor.SaveChangesAsync();
        await ProcessarAsync(processador);

        Assert.Equal(EmailB, Assert.Single(email.Entregues).Recipient);
        var entrega = await consumidor.Set<CommunicationDelivery>().SingleAsync(item => item.UserId == ValidadorA);
        Assert.Equal(DeliveryStatus.Suppressed, entrega.Status);
    }

    [MySqlGmudFact]
    public async Task EnvioConcorrenteEnfileiraUmaVezESuprimeEmailDeQuemJaValidou()
    {
        await using var produtor = _banco.AbrirContexto();
        await PrepararContasAsync(produtor);
        var gmud = Nova(DadosDoisValidadores());
        produtor.Add(gmud);
        await produtor.SaveChangesAsync();

        async Task<bool> TentarEnviarAsync()
        {
            await using var db = _banco.AbrirContexto();
            try
            {
                await Envio(db).Handle(new(gmud.Id), default);
                return true;
            }
            catch (GmudOperacaoInvalidaException)
            {
                return false;
            }
        }

        Assert.Single(await Task.WhenAll(TentarEnviarAsync(), TentarEnviarAsync()), sucesso => sucesso);
        await using var validacao = _banco.AbrirContexto();
        await ValidarAsync(validacao, gmud.Id, ValidadorA, StatusValidacao.DeAcordo);

        var email = new SmtpSimulado();
        await using var consumidor = _banco.AbrirContexto();
        Assert.Equal(2, await consumidor.Set<OutboxEvent>().CountAsync(item => item.ResourceId == gmud.Id));
        await ProcessarAsync(Processador(consumidor, email, new LogCapturado()));
        Assert.Equal(EmailB, Assert.Single(email.Entregues).Recipient);
        var entrega = await consumidor.Set<CommunicationDelivery>().SingleAsync(item => item.UserId == ValidadorA);
        Assert.Equal(DeliveryStatus.Suppressed, entrega.Status);
    }

    [MySqlGmudFact]
    public async Task ReenvioSuprimeNotificacaoAtrasadaDoPlanoOriginal()
    {
        await using var produtor = _banco.AbrirContexto();
        await PrepararContasAsync(produtor);
        var gmud = Nova(DadosDoisValidadores());
        produtor.Add(gmud);
        await produtor.SaveChangesAsync();
        var envio = Envio(produtor);
        await envio.Handle(new(gmud.Id), default);
        await ValidarAsync(produtor, gmud.Id, ValidadorA, StatusValidacao.NaoDeAcordo, "Ajustar o plano");
        await envio.Handle(new(gmud.Id), default);

        var email = new SmtpSimulado();
        await using var consumidor = _banco.AbrirContexto();
        await ProcessarAsync(Processador(consumidor, email, new LogCapturado()));
        Assert.Empty(email.Entregues);
        var entregas = await consumidor.Set<CommunicationDelivery>().ToListAsync();
        Assert.Equal(2, entregas.Count);
        Assert.All(entregas, item => Assert.Equal(DeliveryStatus.Suppressed, item.Status));
    }

    private static T Formulario<T>(DadosGmud dados) =>
        JsonSerializer.Deserialize<T>(JsonSerializer.Serialize(dados))!;

    private static EnviarGmudHandler Envio(RapidWikiDbContext db) =>
        new(SolicitanteAtual, new GmudRepository(db), new CommunicationStore(db, SolicitanteAtual, []));

    private static Task<Guid> ValidarAsync(RapidWikiDbContext db, Guid id, Guid validador,
        StatusValidacao status, string? observacao = null) =>
        new RegistrarValidacaoGmudHandler(new Sessao(validador), new GmudRepository(db), new UsuarioRepository(db))
            .Handle(new(id, status, observacao), default);

    private static CommunicationProcessor Processador(RapidWikiDbContext db, SmtpSimulado email, LogCapturado log)
    {
        var politica = new GmudInitialValidationAccess(db, new RoleAccess(db, Options.Create(new IdentityOptions())));
        var outbox = new CommunicationStore(db, new Sessao(Guid.Empty), [politica]);
        return new(db, outbox, email, log, Options.Create(new PasswordRecoveryOptions { FrontendUrl = Origem }));
    }

    private static async Task ProcessarAsync(CommunicationProcessor processador)
    {
        while (await processador.ExpandAsync(default)) { }
        while (await processador.DeliverAsync(default)) { }
    }

    private static async Task PrepararContasAsync(RapidWikiDbContext db)
    {
        foreach (var (usuario, email, nivel) in new[]
        {
            (ValidadorA, EmailA, "editor"), (ValidadorB, EmailB, "gestor"),
            (Gerente, "admin@example.test", "admin")
        })
        {
            var perfil = new IdentityRole<Guid> { Id = Guid.NewGuid(), NormalizedName = nivel.ToUpperInvariant() };
            db.AddRange(perfil, new IdentityUser<Guid> { Id = usuario, Email = email, EmailConfirmed = true },
                new IdentityUserRole<Guid> { RoleId = perfil.Id, UserId = usuario },
                new IdentityRoleClaim<Guid> { RoleId = perfil.Id, ClaimType = Permissions.LevelClaim, ClaimValue = nivel },
                new IdentityRoleClaim<Guid> { RoleId = perfil.Id, ClaimType = Permissions.Claim, ClaimValue = Permissions.Gmuds.Consultar },
                new IdentityRoleClaim<Guid> { RoleId = perfil.Id, ClaimType = Permissions.Claim, ClaimValue = Permissions.Gmuds.RegistrarValidacao });
        }
        db.Users.AddRange(new[] { ResponsavelTecnico, Executor }.Select(id =>
            new IdentityUser<Guid> { Id = id, EmailConfirmed = true }));
        await db.SaveChangesAsync();
    }

    private sealed record Sessao(Guid Id) : ICurrentUser
    {
        public string Role => Roles.Editor;
        public bool IsInRole(string role) => role == Role;
    }

    private sealed class SmtpSimulado : IEmailService
    {
        public string? Falha { get; set; }
        public List<EmailMessage> Entregues { get; } = [];

        public Task SendAsync(EmailMessage message, CancellationToken cancellationToken)
        {
            if (message.Recipient == Falha)
                throw new IOException(message.Recipient);

            Entregues.Add(message);
            return Task.CompletedTask;
        }
    }

    private sealed class LogCapturado : ILogger<CommunicationProcessor>
    {
        public List<string> Avisos { get; } = [];
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => logLevel == LogLevel.Warning;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            if (IsEnabled(logLevel))
                Avisos.Add(formatter(state, exception));
        }
    }
}
