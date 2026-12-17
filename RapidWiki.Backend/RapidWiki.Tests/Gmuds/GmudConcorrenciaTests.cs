using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using RapidWiki.Application.AprovarEmergencialGmud;
using RapidWiki.Application.Common.Authorization;
using RapidWiki.Application.EnviarGmud;
using RapidWiki.Application.Exceptions;
using RapidWiki.Application.Interfaces;
using RapidWiki.Application.RegistrarAvaliacaoGmud;
using RapidWiki.Application.RegistrarValidacaoGmud;
using RapidWiki.Domain.Entities;
using RapidWiki.Domain.Enums;
using RapidWiki.Domain.Gmuds;
using RapidWiki.Infrastructure.Communication;
using RapidWiki.Infrastructure.Persistence;
using RapidWiki.Infrastructure.Persistence.Repositories;
using static RapidWiki.Tests.Gmuds.GmudFixture;

namespace RapidWiki.Tests.Gmuds;

public sealed class GmudConcorrenciaTests(GmudMySqlFixture banco) : IClassFixture<GmudMySqlFixture>
{
    [MySqlGmudFact]
    public async Task DuasValidacoesConcorrentesAprovam()
    {
        var gmud = Nova(DadosDoisValidadores());
        gmud.Enviar(Solicitante, "GMUD-2000-0001");
        await InserirAsync(gmud);

        await EmParaleloAsync("FOR UPDATE",
            db => ValidarAsync(db, gmud.Id, ValidadorA),
            db => ValidarAsync(db, gmud.Id, ValidadorB));

        var atual = await LerAsync(gmud.Id);
        Assert.Equal(StatusGmud.Aprovada, atual.Status);
        Assert.All(atual.Validadores, v => Assert.Equal(StatusValidacao.DeAcordo, v.StatusValidacao));
        Assert.Equal(2, atual.Historico.Count(h => h.Acao == AcaoGmud.ValidacaoRegistrada));
        Assert.Single(atual.Historico, h => h.Acao == AcaoGmud.Aprovada);
    }

    [MySqlGmudFact]
    public async Task DuasAvaliacoesConcorrentesConcluem()
    {
        var gmud = Nova(DadosDoisValidadores());
        gmud.Enviar(Solicitante, "GMUD-2000-0002");
        TodosDeAcordo(gmud);
        gmud.IniciarExecucao(AtorTecnico, gmud.Codigo!);
        Encerrar(Preparar(gmud));
        await InserirAsync(gmud);

        await EmParaleloAsync("FOR UPDATE",
            db => AvaliarAsync(db, gmud.Id, ValidadorA),
            db => AvaliarAsync(db, gmud.Id, ValidadorB));

        var atual = await LerAsync(gmud.Id);
        Assert.Equal(StatusGmud.Concluida, atual.Status);
        Assert.Equal(2, atual.Historico.Count(h => h.Acao == AcaoGmud.AvaliacaoRegistrada));
        Assert.Single(atual.Historico, h => h.Acao == AcaoGmud.Concluida);
    }

    [MySqlGmudFact]
    public async Task AprovacaoEmergencialEAvaliacaoFinalConcorrentesConcluem()
    {
        var gmud = Nova(DadosEmergencial());
        gmud.IniciarExecucao(AtorTecnico, "GMUD-2000-0003");
        Encerrar(Preparar(gmud));
        await InserirAsync(gmud);

        await EmParaleloAsync("FOR UPDATE",
            db => new AprovarEmergencialGmudHandler(
                new AtorDaSessao(Gerente), new GmudRepository(db), new UsuarioRepository(db))
                .Handle(new(gmud.Id, "Aprovada"), CancellationToken.None),
            db => AvaliarAsync(db, gmud.Id, ValidadorA));

        var atual = await LerAsync(gmud.Id);
        Assert.Equal(StatusGmud.Concluida, atual.Status);
        Assert.Equal(Gerente, atual.AprovadorId);
        Assert.Single(atual.Historico, h => h.Acao == AcaoGmud.Aprovada);
        Assert.Single(atual.Historico, h => h.Acao == AcaoGmud.AvaliacaoRegistrada);
        Assert.Single(atual.Historico, h => h.Acao == AcaoGmud.Concluida);
    }

    [MySqlGmudFact]
    public async Task AlteracaoDePassoInvalidaEncerramentoObsoletoEPreservaHistorico()
    {
        var gmud = Nova();
        gmud.Enviar(Solicitante, "GMUD-2000-0004");
        TodosDeAcordo(gmud);
        gmud.IniciarExecucao(AtorTecnico, gmud.Codigo!);
        Preparar(gmud);
        await InserirAsync(gmud);

        await using var contextoPasso = banco.AbrirContexto();
        await using var contextoEncerramento = banco.AbrirContexto();
        var repoPasso = new GmudRepository(contextoPasso);
        var repoEncerramento = new GmudRepository(contextoEncerramento);
        var mudanca = (await repoPasso.GetCompletaAsync(gmud.Id))!;
        var obsoleta = (await repoEncerramento.GetCompletaAsync(gmud.Id))!;

        mudanca.RegistrarStatusPasso(AtorTecnico, mudanca.PassosExecucao.First().Id, StatusPassoGmud.Falhou);
        await repoPasso.SalvarAsync(CancellationToken.None);
        Encerrar(obsoleta);

        await Assert.ThrowsAsync<ConflictException>(() => repoEncerramento.SalvarAsync(CancellationToken.None));
        var atual = await LerAsync(gmud.Id);
        Assert.Equal(StatusGmud.EmExecucao, atual.Status);
        Assert.Equal(StatusPassoGmud.Falhou, atual.PassosExecucao.First().Status);
        Assert.DoesNotContain(atual.Historico, h => h.Acao == AcaoGmud.ExecucaoEncerrada);
    }

    [MySqlGmudFact]
    public async Task NumeracaoParteDoMaiorCodigoExistenteEReservasConcorrentesSaoAtomicas()
    {
        var ano = TimeZoneInfo.ConvertTimeBySystemTimeZoneId(DateTime.UtcNow, "America/Sao_Paulo").Year;
        var legadoMenor = Nova();
        legadoMenor.Enviar(Solicitante, $"GMUD-{ano}-9999");
        var legadoMaior = Nova();
        legadoMaior.Enviar(Solicitante, $"GMUD-{ano}-10000");
        var primeiro = Nova();
        var segundo = Nova();
        var invalido = Nova(DadosEmergencial());
        await InserirAsync(legadoMenor, legadoMaior, primeiro, segundo, invalido);

        // Reaplica somente a migration incremental com códigos da instalação anterior.
        await using var db = banco.AbrirContexto();
        var migrator = db.GetService<IMigrator>();
        await migrator.MigrateAsync("20261211153157_AddGmud");
        await migrator.MigrateAsync();

        await Assert.ThrowsAsync<GmudOperacaoInvalidaException>(() => EnviarAsync(db, invalido.Id));
        Assert.Null((await LerAsync(invalido.Id)).Codigo);

        await EmParaleloAsync("INSERT INTO GmudSequencias",
            contexto => EnviarAsync(contexto, primeiro.Id),
            contexto => EnviarAsync(contexto, segundo.Id));

        var codigos = new[] { (await LerAsync(primeiro.Id)).Codigo, (await LerAsync(segundo.Id)).Codigo };
        Assert.Equal(new[] { $"GMUD-{ano}-10001", $"GMUD-{ano}-10002" }, codigos.Order());
    }

    private async Task InserirAsync(params Gmud[] gmuds)
    {
        await using var db = banco.AbrirContexto();
        db.Gmuds.AddRange(gmuds);
        await db.SaveChangesAsync();
    }

    private async Task<Gmud> LerAsync(Guid id)
    {
        await using var db = banco.AbrirContexto();
        return (await new GmudRepository(db).GetCompletaAsync(id))!;
    }

    private async Task EmParaleloAsync(
        string comandoDisputado, Func<RapidWikiDbContext, Task> primeiro, Func<RapidWikiDbContext, Task> segundo)
    {
        var disputa = new DisputaSql(comandoDisputado);
        await using var db1 = banco.AbrirContexto(disputa);
        await using var db2 = banco.AbrirContexto(disputa);
        await Task.WhenAll(primeiro(db1), segundo(db2));
    }

    private static Task<Guid> ValidarAsync(RapidWikiDbContext db, Guid id, Guid usuario) =>
        new RegistrarValidacaoGmudHandler(new AtorDaSessao(usuario), new GmudRepository(db), new UsuarioRepository(db))
            .Handle(new(id, StatusValidacao.DeAcordo, null), CancellationToken.None);

    private static Task<Guid> AvaliarAsync(RapidWikiDbContext db, Guid id, Guid usuario) =>
        new RegistrarAvaliacaoGmudHandler(new AtorDaSessao(usuario), new GmudRepository(db), new UsuarioRepository(db))
            .Handle(new(id, StatusAvaliacao.SemRessalvas, "Execução avaliada"), CancellationToken.None);

    private static Task<Guid> EnviarAsync(RapidWikiDbContext db, Guid id)
    {
        var sessao = new AtorDaSessao(Solicitante);
        return new EnviarGmudHandler(sessao, new GmudRepository(db), new CommunicationStore(db, sessao, []))
            .Handle(new(id), CancellationToken.None);
    }

    private sealed record AtorDaSessao(Guid Id) : ICurrentUser
    {
        public string Role => Roles.Editor;
        public bool IsInRole(string role) => role == Role;
    }

    private sealed class DisputaSql(string comandoDisputado) : DbCommandInterceptor
    {
        private readonly TaskCompletionSource _ambasProntas = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int _chegaram;

        public override async ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(
            DbCommand command, CommandEventData eventData, InterceptionResult<int> result,
            CancellationToken cancellationToken = default)
        {
            if (command.CommandText.Contains(comandoDisputado, StringComparison.Ordinal))
            {
                if (Interlocked.Increment(ref _chegaram) == 2)
                    _ambasProntas.SetResult();
                await _ambasProntas.Task.WaitAsync(TimeSpan.FromSeconds(20), cancellationToken);
            }

            return result;
        }
    }
}
