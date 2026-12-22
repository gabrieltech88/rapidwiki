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
using RapidWiki.Application.Gmuds;
using RapidWiki.Application.RegistrarValidacaoGmud;
using RapidWiki.Application.UpdateGmud;
using RapidWiki.Domain.Entities;
using RapidWiki.Domain.Enums;
using RapidWiki.Domain.Gmuds;
using RapidWiki.Infrastructure.Communication;
using RapidWiki.Infrastructure.Persistence;
using RapidWiki.Infrastructure.Persistence.Repositories;
using RapidWiki.Infrastructure.Services;
using RapidWiki.Infrastructure.Services.Email;
using RapidWiki.Infrastructure.Services.PasswordRecovery;
using static RapidWiki.Tests.Gmuds.GmudFixture;

namespace RapidWiki.Tests.Gmuds;

public sealed class GmudEmailTests : IAsyncLifetime
{
    private const string EmailA = "validador-a@example.test";
    private const string EmailTecnico = "responsavel-tecnico@example.test";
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

        var email = new EmailCapturado();
        await using var consumidor = _banco.AbrirContexto();
        var processador = Processador(consumidor, email, new LogCapturado());
        var evento = await consumidor.Set<OutboxEvent>().Include(item => item.Targets)
            .SingleAsync(item => item.ResourceId == id);
        Assert.Equal(new[] { ValidadorA, ValidadorB }, evento.Targets.Select(item => item.UserId).Order());
        Assert.True(evento.Email && evento.Internal);
        await ProcessarAsync(processador);

        Assert.Equal(1, await consumidor.Set<CommunicationDelivery>().CountAsync(item =>
            item.EventId == evento.Id && item.UserId == Gerente && item.Channel == CommunicationChannel.Internal &&
            item.Status == DeliveryStatus.Delivered));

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
        var devolvida = await consumidor.Set<OutboxEvent>().Include(item => item.Targets)
            .SingleAsync(item => item.ResourceId == id && item.Subject.EndsWith("Devolvida para ajustes"));
        Assert.Equal(Solicitante, Assert.Single(devolvida.Targets).UserId);
        await envio.Handle(new(id), default);
        await ValidarAsync(produtor, id, ValidadorA, StatusValidacao.DeAcordo);
        await ValidarAsync(produtor, id, ValidadorB, StatusValidacao.DeAcordo);
        await new UpdateGmudHandler(SolicitanteAtual, repositorio, usuarios).Handle(
            edicao with { Titulo = "Mudança aprovada revisada" }, default);
        Assert.Equal(StatusGmud.EmValidacao, atual.Status);
        Assert.Equal(2, await consumidor.Set<OutboxEvent>().CountAsync(item =>
            item.ResourceId == id && item.ResourceKind == GmudCommunication.ValidationKind));
        Assert.False(await consumidor.Set<OutboxEvent>().AnyAsync(item =>
            item.ResourceId == id && item.ResourceKind == GmudCommunication.ReminderKind && !item.Cancelled));
    }

    [MySqlGmudFact]
    public async Task DepartamentosRecebemAvisosGeraisUmaVezPorCanalEAAlteracaoAvisaOsDoisPlanos()
    {
        await using var produtor = _banco.AbrirContexto();
        await PrepararContasAsync(produtor);
        var redes = new Departamento("Redes");
        var suporte = new Departamento("Suporte");
        var operacoes = new Departamento("Operações");
        var membroAnterior = new Usuario(Guid.NewGuid(), "Membro de Redes e Suporte");
        var membroNovo = new Usuario(Guid.NewGuid(), "Membro de Operações");
        const string emailAnterior = "membro-anterior@example.test";
        const string emailNovo = "membro-novo@example.test";
        produtor.AddRange(redes, suporte, operacoes, membroAnterior, membroNovo);
        membroAnterior.Atualizar(membroAnterior.Nome, [redes, suporte]);
        membroNovo.Atualizar(membroNovo.Nome, [operacoes]);
        var validador = await produtor.Usuarios.SingleAsync(item => item.Id == ValidadorA);
        validador.Atualizar(validador.Nome, [redes, suporte]);
        var tecnico = await produtor.Usuarios.SingleAsync(item => item.Id == ResponsavelTecnico);
        tecnico.Atualizar(tecnico.Nome, [redes, suporte]);

        var roleId = await produtor.UserRoles.Where(item => item.UserId == ValidadorA).Select(item => item.RoleId).SingleAsync();
        foreach (var (membro, email) in new[] { (membroAnterior, emailAnterior), (membroNovo, emailNovo) })
        {
            produtor.AddRange(new IdentityUser<Guid> { Id = membro.Id, Email = email, EmailConfirmed = true },
                new IdentityUserRole<Guid> { UserId = membro.Id, RoleId = roleId });
        }
        await produtor.SaveChangesAsync();

        var repositorio = new GmudRepository(produtor);
        var usuarios = new UsuarioRepository(produtor);
        var dados = DadosDoisValidadores();
        var rascunho = Formulario<CreateGmudRequest>(dados) with { DepartamentoImpactadoIds = [redes.Id, suporte.Id] };
        var id = await new CreateGmudHandler(SolicitanteAtual, repositorio, usuarios).Handle(rascunho, default);
        Assert.Empty(await produtor.Set<OutboxEvent>().ToListAsync());

        var catalogo = new GmudCatalogRepository(produtor);
        await new StatusTipoGmudHandler(catalogo).Handle(new(TipoGmud.Normal, false), default);
        await Envio(produtor).Handle(new(id), default);
        await ValidarAsync(produtor, id, ValidadorA, StatusValidacao.DeAcordo);
        await ValidarAsync(produtor, id, ValidadorB, StatusValidacao.DeAcordo);

        var emailSimulado = new EmailCapturado(SmtpLocal());
        await using var consumidor = _banco.AbrirContexto();
        var processador = Processador(consumidor, emailSimulado, new LogCapturado());
        await ProcessarAsync(processador);
        var eventos = consumidor.Set<OutboxEvent>().Include(item => item.Targets).Where(item => item.ResourceId == id);
        var validacao = await eventos.SingleAsync(item => item.ResourceKind == GmudCommunication.ValidationKind);
        var aprovada = await eventos.SingleAsync(item => item.Subject.EndsWith("Aprovada"));
        Assert.DoesNotContain(validacao.Targets, item => item.UserId == ResponsavelTecnico ||
            item.UserId == membroAnterior.Id || item.UserId == membroNovo.Id);
        Assert.Single(aprovada.Targets, item => item.UserId == ValidadorA);
        Assert.Single(aprovada.Targets, item => item.UserId == ResponsavelTecnico);
        Assert.Single(emailSimulado.Entregues, item => item.Recipient == EmailTecnico && item.Subject == aprovada.Subject);
        Assert.Single(aprovada.Targets, item => item.UserId == membroAnterior.Id);
        Assert.DoesNotContain(aprovada.Targets, item => item.UserId == membroNovo.Id);
        Assert.Single(emailSimulado.Entregues, item => item.Recipient == emailAnterior && item.Subject == aprovada.Subject);
        Assert.Single(emailSimulado.Entregues, item => item.Recipient == EmailA && item.Subject == aprovada.Subject);
        var entregas = await consumidor.Set<CommunicationDelivery>().Where(item => item.EventId == aprovada.Id &&
            item.UserId == membroAnterior.Id && item.Status == DeliveryStatus.Delivered).ToArrayAsync();
        Assert.Equal(new[] { CommunicationChannel.Internal, CommunicationChannel.Email }, entregas.Select(item => item.Channel).Order());

        var edicao = Formulario<UpdateGmudRequest>(dados) with { Id = id, DepartamentoImpactadoIds = [operacoes.Id] };
        await new UpdateGmudHandler(SolicitanteAtual, repositorio, usuarios).Handle(edicao, default);
        await ProcessarAsync(processador);
        var alterada = await eventos.SingleAsync(item => item.Subject.EndsWith("Plano alterado"));
        Assert.Single(alterada.Targets, item => item.UserId == membroAnterior.Id);
        Assert.Single(alterada.Targets, item => item.UserId == membroNovo.Id);
        Assert.Single(emailSimulado.Entregues, item => item.Recipient == EmailTecnico && item.Subject == alterada.Subject);
        Assert.Single(emailSimulado.Entregues, item => item.Recipient == emailAnterior && item.Subject == alterada.Subject);
        Assert.Single(emailSimulado.Entregues, item => item.Recipient == emailNovo && item.Subject == alterada.Subject);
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

        var email = new EmailCapturado { Falha = EmailA };
        var log = new LogCapturado();
        await using var consumidor = _banco.AbrirContexto();
        var processador = Processador(consumidor, email, log);
        await ProcessarAsync(processador);

        Assert.Equal(EmailB, Assert.Single(email.Entregues).Recipient);
        var aviso = Assert.Single(log.Avisos);
        Assert.Contains(nameof(IOException), aviso);
        Assert.Contains("Tentativa 1", aviso);
        Assert.DoesNotContain(EmailA, aviso);
        var entrega = await consumidor.Set<CommunicationDelivery>().SingleAsync(item => item.UserId == ValidadorA && item.Channel == CommunicationChannel.Email);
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

        var email = new EmailCapturado();
        await using var consumidor = _banco.AbrirContexto();
        var processador = Processador(consumidor, email, new LogCapturado());
        Assert.True(await processador.ExpandAsync(default));
        Assert.False(await processador.ExpandAsync(default));

        var perfil = await produtor.UserRoles.SingleAsync(item => item.UserId == ValidadorA);
        var consulta = await produtor.RoleClaims.SingleAsync(item =>
            item.RoleId == perfil.RoleId && item.ClaimValue == Permissions.Gmuds.Consultar);
        produtor.RoleClaims.Remove(consulta);
        await produtor.SaveChangesAsync();
        await ProcessarAsync(processador);

        Assert.Equal(EmailB, Assert.Single(email.Entregues).Recipient);
        var entrega = await consumidor.Set<CommunicationDelivery>().SingleAsync(item => item.UserId == ValidadorA && item.Channel == CommunicationChannel.Email);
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

        var email = new EmailCapturado();
        await using var consumidor = _banco.AbrirContexto();
        Assert.Equal(1, await consumidor.Set<OutboxEvent>().CountAsync(item => item.ResourceId == gmud.Id));
        await ProcessarAsync(Processador(consumidor, email, new LogCapturado()));
        Assert.Equal(EmailB, Assert.Single(email.Entregues).Recipient);
        var entrega = await consumidor.Set<CommunicationDelivery>().SingleAsync(item => item.UserId == ValidadorA && item.Channel == CommunicationChannel.Email);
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

        var email = new EmailCapturado();
        await using var consumidor = _banco.AbrirContexto();
        await ProcessarAsync(Processador(consumidor, email, new LogCapturado()));
        Assert.Equal(new[] { EmailA, EmailB }, email.Entregues.Select(item => item.Recipient).Order());
        var cycles = await consumidor.Set<OutboxEvent>().Where(item => item.ResourceKind == GmudCommunication.ValidationKind)
            .ToListAsync();
        var original = Assert.Single(cycles, item => item.Cancelled);
        var resend = Assert.Single(cycles, item => !item.Cancelled);
        var deliveries = await consumidor.Set<CommunicationDelivery>().Where(item => item.Channel == CommunicationChannel.Email)
            .ToListAsync();
        Assert.All(deliveries.Where(item => item.EventId == original.Id),
            item => Assert.Equal(DeliveryStatus.Suppressed, item.Status));
        Assert.Equal(2, deliveries.Count(item => item.EventId == resend.Id && item.Status == DeliveryStatus.Delivered));
    }

    [MySqlGmudFact]
    public async Task MatrizUsaParticipantesCadastradosEPassosIndependentes()
    {
        await using var db = _banco.AbrirContexto();
        await PrepararContasAsync(db);
        var role = await db.UserRoles.Where(item => item.UserId == ValidadorB).Select(item => item.RoleId).SingleAsync();
        db.AddRange(new RapidWiki.Domain.Entities.Usuario(UsuarioComum, "Gestor envolvido"),
            new IdentityUser<Guid> { Id = UsuarioComum, Email = "gestor@example.test", EmailConfirmed = true },
            new IdentityUser<Guid> { Id = Solicitante, Email = "autor@example.test", EmailConfirmed = true },
            new IdentityUserRole<Guid> { UserId = UsuarioComum, RoleId = role },
            new IdentityUserRole<Guid> { UserId = Solicitante, RoleId = role });
        var gmud = Nova(DadosDoisValidadores() with
        {
            GestorIds = [ValidadorB, UsuarioComum],
            PassosExecucao = [new("Passo 1", "Equipe"), new("Passo 2", "Executor", Executor)],
            Comunicacoes =
            [
                new("Gestão", "externo@example.test", CanalComunicacao.Email, MomentoComunicacao.Antes, Gerente),
                new("Operação", EmailTecnico, CanalComunicacao.Email, MomentoComunicacao.Inicio, ResponsavelTecnico)
            ]
        });
        db.Add(gmud);
        await db.SaveChangesAsync();
        await using var consumidor = _banco.AbrirContexto();
        var email = new EmailCapturado(SmtpLocal());
        var processador = Processador(consumidor, email, new LogCapturado());
        await Envio(db).Handle(new(gmud.Id), default);
        await ProcessarAsync(processador);
        await ValidarAsync(db, gmud.Id, ValidadorA, StatusValidacao.DeAcordo);
        await ValidarAsync(db, gmud.Id, ValidadorB, StatusValidacao.DeAcordo);
        var repo = new GmudRepository(db);
        await ProcessarAsync(processador);
        await repo.ConfirmarTransicaoAsync(gmud.Id, atual =>
        {
            atual.IniciarExecucao(AtorTecnico, Codigo);
            // Disponibilidade independe da conclusão do passo anterior.
            Assert.All(atual.Passos, passo => Assert.Equal(StatusPassoGmud.Pendente, passo.Status));
            return Task.CompletedTask;
        }, default);
        await ProcessarAsync(processador);
        await repo.ConfirmarTransicaoAsync(gmud.Id, atual =>
        {
            Preparar(atual);
            Encerrar(atual);
            return Task.CompletedTask;
        }, default);
        await ProcessarAsync(processador);
        await repo.ConfirmarTransicaoAsync(gmud.Id, atual =>
        {
            TodosAvaliam(atual);
            return Task.CompletedTask;
        }, default);

        await ProcessarAsync(processador);

        var events = await db.Set<OutboxEvent>().AsNoTracking().Include(item => item.Targets)
            .Where(item => item.ResourceId == gmud.Id && item.ResourceKind != GmudCommunication.ReminderKind)
            .ToListAsync();
        void Audience(string subject, params Guid[] expected)
        {
            var item = Assert.Single(events, row => row.Subject.EndsWith($" — {subject}", StringComparison.Ordinal));
            Assert.True(item.Internal && item.Email);
            Assert.Equal(expected.Order(), item.Targets.Select(target => target.UserId).Order());
            Assert.DoesNotContain("externo@example.test", item.Text);
        }

        Guid[] all = [Solicitante, ResponsavelTecnico, ValidadorA, ValidadorB, Gerente, Executor, UsuarioComum];
        Audience("Validação pendente", ValidadorA, ValidadorB, UsuarioComum, Solicitante);
        Audience("Passo atribuído", Executor);
        Audience("Aprovada", all);
        Audience("Execução iniciada", all);
        Audience("Passo disponível", Executor);
        Audience("Execução encerrada", all);
        Audience("Validação final pendente", ValidadorA, ValidadorB);
        Audience("Concluída", all);

        var assuntosTecnicos = new[] { "Aprovada", "Execução iniciada", "Execução encerrada", "Concluída" };
        var eventosTecnicos = events.Where(item => assuntosTecnicos.Any(assunto =>
            item.Subject.EndsWith($" — {assunto}", StringComparison.Ordinal))).ToArray();
        Assert.Equal(assuntosTecnicos.Length, eventosTecnicos.Length);
        var entregasTecnicas = await consumidor.Set<CommunicationDelivery>()
            .Where(item => item.UserId == ResponsavelTecnico).ToListAsync();
        Assert.Equal(eventosTecnicos.Length * 2, entregasTecnicas.Count);
        foreach (var evento in eventosTecnicos)
        {
            var entregas = entregasTecnicas.Where(item => item.EventId == evento.Id).ToArray();
            Assert.Equal(new[] { CommunicationChannel.Internal, CommunicationChannel.Email },
                entregas.Select(item => item.Channel).Order());
            Assert.All(entregas, item => Assert.Equal(DeliveryStatus.Delivered, item.Status));
        }
        await ProcessarAsync(processador);
        Assert.Equal(eventosTecnicos.Select(item => item.Subject).Order(),
            email.Entregues.Where(item => item.Recipient == EmailTecnico).Select(item => item.Subject).Order());
    }

    [MySqlGmudFact]
    public async Task LembretesPersistemReagendamECancelamAntesDaEntrega()
    {
        await using var db = _banco.AbrirContexto();
        await PrepararContasAsync(db);
        var start = DateTime.UtcNow.AddDays(5);
        var dados = DadosDoisValidadores() with
        {
            InicioPrevisto = start,
            FimPrevisto = start.AddHours(2),
            Deadline = start.AddHours(3),
            DataAlternativa = start.AddDays(1),
            BackupEm = start.AddDays(-2)
        };
        var gmud = Nova(dados);
        db.Add(gmud);
        await db.SaveChangesAsync();

        async Task Approve()
        {
            await ValidarAsync(db, gmud.Id, ValidadorA, StatusValidacao.DeAcordo);
            await ValidarAsync(db, gmud.Id, ValidadorB, StatusValidacao.DeAcordo);
        }

        await Envio(db).Handle(new(gmud.Id), default);
        await Approve();
        await using var consumer = _banco.AbrirContexto();
        var email = new EmailCapturado(SmtpLocal());
        var processor = Processador(consumer, email, new LogCapturado());
        await ProcessarAsync(processor);
        var reminders = consumer.Set<OutboxEvent>().Where(item =>
            item.ResourceId == gmud.Id && item.ResourceKind == GmudCommunication.ReminderKind);
        var original = await reminders.AsNoTracking().OrderBy(item => item.AvailableAt).ToArrayAsync();
        Assert.Equal(2, original.Length);
        Assert.Equal(start.AddDays(-1), original[0].AvailableAt!.Value, TimeSpan.FromMilliseconds(1));
        Assert.Equal(start.AddHours(-1), original[1].AvailableAt!.Value, TimeSpan.FromMilliseconds(1));
        Assert.False(await consumer.Set<CommunicationDelivery>().AnyAsync(item => item.EventId == original[0].Id));

        await reminders.Where(item => item.Id == original[0].Id)
            .ExecuteUpdateAsync(set => set.SetProperty(item => item.AvailableAt, DateTime.UtcNow.AddMinutes(-1)));
        await ProcessarAsync(processor);
        Assert.Equal(new[] { EmailTecnico, EmailA, EmailB }, email.Entregues
            .Where(item => item.Subject.EndsWith("Lembrete de 1 dia")).Select(item => item.Recipient).Order());

        await reminders.Where(item => item.Id == original[1].Id)
            .ExecuteUpdateAsync(set => set.SetProperty(item => item.AvailableAt, DateTime.UtcNow.AddMinutes(-1)));
        await ProcessarAsync(processor);
        Assert.Equal(new[] { EmailTecnico, EmailA, EmailB }, email.Entregues
            .Where(item => item.Subject.EndsWith("Lembrete de 1 hora")).Select(item => item.Recipient).Order());

        var updated = Formulario<UpdateGmudRequest>(dados with
        {
            InicioPrevisto = start.AddHours(1), FimPrevisto = start.AddHours(3), Deadline = start.AddHours(4)
        }) with { Id = gmud.Id };
        await new UpdateGmudHandler(SolicitanteAtual, new GmudRepository(db), new UsuarioRepository(db))
            .Handle(updated, default);
        await Approve();
        Assert.Equal(2, await reminders.CountAsync(item => item.Cancelled));
        var rescheduled = await reminders.AsNoTracking().Where(item => !item.Cancelled)
            .OrderBy(item => item.AvailableAt).ToArrayAsync();
        Assert.Equal(2, rescheduled.Length);
        Assert.Equal(start.AddDays(-1).AddHours(1), rescheduled[0].AvailableAt!.Value, TimeSpan.FromMilliseconds(1));

        await ProcessarAsync(processor);
        await reminders.Where(item => item.Id == rescheduled[0].Id)
            .ExecuteUpdateAsync(set => set.SetProperty(item => item.AvailableAt, DateTime.UtcNow.AddMinutes(-1)));
        Assert.True(await processor.ExpandAsync(default));
        await new RapidWiki.Application.CancelarGmud.CancelarGmudHandler(SolicitanteAtual, new GmudRepository(db))
            .Handle(new(gmud.Id, "Janela cancelada"), default);
        await ProcessarAsync(processor);
        Assert.Equal(4, await reminders.CountAsync(item => item.Cancelled));
        Assert.Single(email.Entregues, item => item.Recipient == EmailTecnico && item.Subject.EndsWith("Cancelada"));
        Assert.Equal(new[] { EmailTecnico, EmailA, EmailB }, email.Entregues
            .Where(item => item.Subject.EndsWith("Lembrete de 1 dia")).Select(item => item.Recipient).Order());
        Assert.True(await consumer.Set<CommunicationDelivery>().AnyAsync(item =>
            item.EventId == rescheduled[0].Id && item.Status == DeliveryStatus.Suppressed));
    }

    private static T Formulario<T>(DadosGmud dados) =>
        JsonSerializer.Deserialize<T>(JsonSerializer.Serialize(dados))!;

    private static EnviarGmudHandler Envio(RapidWikiDbContext db) =>
        new(SolicitanteAtual, new GmudRepository(db));

    private static Task<Guid> ValidarAsync(RapidWikiDbContext db, Guid id, Guid validador,
        StatusValidacao status, string? observacao = null) =>
        new RegistrarValidacaoGmudHandler(new Sessao(validador), new GmudRepository(db), new UsuarioRepository(db))
            .Handle(new(id, status, observacao), default);

    private static CommunicationProcessor Processador(RapidWikiDbContext db, IEmailService email, LogCapturado log)
    {
        var roles = new RoleAccess(db, Options.Create(new IdentityOptions()));
        var outbox = new CommunicationStore(db, new Sessao(Guid.Empty),
            [new GmudInitialValidationAccess(db, roles), new GmudNotificationAccess(db, roles),
             new GmudValidationAccess(db, roles), new GmudReminderAccess(db, roles), new GmudFinalValidationAccess(db, roles)]);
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
            (Gerente, "admin@example.test", "admin"), (ResponsavelTecnico, EmailTecnico, "leitor")
        })
        {
            var perfil = new IdentityRole<Guid> { Id = Guid.NewGuid(), NormalizedName = nivel.ToUpperInvariant() };
            db.AddRange(perfil, new IdentityUser<Guid> { Id = usuario, Email = email, EmailConfirmed = true },
                new IdentityUserRole<Guid> { RoleId = perfil.Id, UserId = usuario },
                new IdentityRoleClaim<Guid> { RoleId = perfil.Id, ClaimType = Permissions.LevelClaim, ClaimValue = nivel },
                new IdentityRoleClaim<Guid> { RoleId = perfil.Id, ClaimType = Permissions.Claim, ClaimValue = Permissions.Gmuds.Consultar });
            if (nivel != "leitor")
                db.RoleClaims.Add(new IdentityRoleClaim<Guid> { RoleId = perfil.Id, ClaimType = Permissions.Claim, ClaimValue = Permissions.Gmuds.RegistrarValidacao });
        }
        db.Users.Add(new IdentityUser<Guid> { Id = Executor, EmailConfirmed = true });
        await db.SaveChangesAsync();
    }

    private sealed record Sessao(Guid Id) : ICurrentUser
    {
        public string Role => Roles.Editor;
        public bool IsInRole(string role) => role == Role;
    }

    private static IEmailService? SmtpLocal()
    {
        var porta = Environment.GetEnvironmentVariable("RAPIDWIKI_GMUD_TEST_SMTP_PORT");
        if (string.IsNullOrWhiteSpace(porta))
            return null;

        return new SmtpEmailService(Options.Create(new SmtpOptions
        {
            Host = "127.0.0.1",
            Port = int.Parse(porta, System.Globalization.CultureInfo.InvariantCulture),
            FromAddress = "rapidwiki@example.test",
            Password = "smtp-teste"
        }));
    }

    private sealed class EmailCapturado(IEmailService? transporte = null) : IEmailService
    {
        public string? Falha { get; set; }
        public List<EmailMessage> Entregues { get; } = [];

        public async Task SendAsync(EmailMessage message, CancellationToken cancellationToken)
        {
            if (message.Recipient == Falha)
                throw new IOException(message.Recipient);

            if (transporte is not null)
                await transporte.SendAsync(message, cancellationToken);

            Entregues.Add(message);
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
