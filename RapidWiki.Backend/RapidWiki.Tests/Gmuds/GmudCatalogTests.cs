using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using RapidWiki.Application.Exceptions;
using RapidWiki.Application.Gmuds;
using RapidWiki.Domain.Entities;
using RapidWiki.Domain.Gmuds;
using RapidWiki.Infrastructure.Persistence.Repositories;
using static RapidWiki.Tests.Gmuds.GmudFixture;

namespace RapidWiki.Tests.Gmuds;

public sealed class GmudCatalogTests : IAsyncLifetime
{
    private readonly GmudMySqlFixture _mysql = new();

    public Task InitializeAsync() => _mysql.InitializeAsync();
    public Task DisposeAsync() => _mysql.DisposeAsync();

    [MySqlGmudFact]
    public async Task MigrationMaterializaReferenciasSemReescreverCamposHistoricos()
    {
        await using var db = _mysql.AbrirContexto();
        var gmud = Nova(DadosValidos() with { AmbientesAfetados = ["INFRAESTRUTURA - POP", "AMBIENTE HISTÓRICO"] });
        db.Add(gmud);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        var migrator = db.GetService<IMigrator>();
        await migrator.MigrateAsync("20261217132728_AddGmudNotificationMatrix");
        await migrator.MigrateAsync();
        var atual = (await new GmudRepository(db).GetCompletaAsync(gmud.Id))!;
        Assert.Equal(gmud.AmbientesAfetados, atual.AmbientesAfetados);
        Assert.Equal(2, atual.AmbientesSelecionados.Count);
        Assert.Equal("Indisponibilidade e impacto aos clientes", atual.ImpactoOpcaoNome);
        Assert.Equal(gmud.DuracaoIndisponibilidadeMinutos, atual.DuracaoIndisponibilidadeMinutos);
        Assert.Equal(gmud.QuantidadeClientes, atual.QuantidadeClientes);
        var options = new GmudCatalogRepository(db);
        Assert.DoesNotContain("AMBIENTE HISTÓRICO", await options.ListarNomesAmbientesAsync(false, default));
        Assert.Contains("AMBIENTE HISTÓRICO", await options.ListarNomesAmbientesAsync(true, default));
    }

    [MySqlGmudFact]
    public async Task AmbienteForaDoCatalogoERecusadoEmGravacaoLegada()
    {
        await using var db = _mysql.AbrirContexto();
        var gmud = Nova();
        var selecao = new GmudCatalogSelection(null, null, false, ["AMBIENTE DESCONHECIDO"], true, true);
        await Assert.ThrowsAsync<GmudOperacaoInvalidaException>(() =>
            new GmudRepository(db).CriarComCatalogosAsync(gmud, selecao, default));
        Assert.False(await db.Gmuds.AnyAsync(item => item.Id == gmud.Id));
    }

    [MySqlGmudFact]
    public async Task OpcoesEmUsoMantemNomesEImpedemExclusaoOuNovasSelecoesInativas()
    {
        await using var db = _mysql.AbrirContexto();
        var catalog = new GmudCatalogRepository(db);
        var ambiente = new GmudCatalogOption(GmudCatalogKind.Ambiente, "Laboratório", false, false);
        var impacto = new GmudCatalogOption(GmudCatalogKind.Impacto, "Impacto localizado", true, true);
        var livre = new GmudCatalogOption(GmudCatalogKind.Ambiente, "Sem referências", false, false);
        foreach (var item in new[] { ambiente, impacto, livre }) catalog.Adicionar(item);
        await catalog.SalvarAsync(default);
        var dados = DadosValidos();
        var gmud = Nova(dados);
        var repo = new GmudRepository(db);
        var selecao = new GmudCatalogSelection([ambiente.Id], impacto.Id, true, [], true, true);
        await repo.CriarComCatalogosAsync(gmud, selecao, default);

        ambiente.Atualizar("Laboratório renomeado", false, false);
        ambiente.DefinirStatus(false);
        impacto.Atualizar("Impacto revisado", false, false);
        impacto.DefinirStatus(false);
        catalog.Remover(livre);
        await catalog.SalvarAsync(default);
        db.ChangeTracker.Clear();

        await repo.ConfirmarTransicaoAsync(gmud.Id, async item =>
        {
            await repo.AplicarCatalogosAsync(item, selecao, default);
            item.Atualizar(Solicitante, dados with { AmbientesAfetados = item.AmbientesAfetados, Titulo = "Ajuste do plano" });
        }, default);

        var saved = (await repo.GetCompletaAsync(gmud.Id))!;
        Assert.Equal("Laboratório", Assert.Single(saved.AmbientesAfetados));
        Assert.Equal("Impacto localizado", saved.ImpactoOpcaoNome);
        Assert.True(saved.HaveraIndisponibilidade && saved.ImpactaClientes);
        Assert.Null(await catalog.ObterAsync(GmudCatalogKind.Ambiente, livre.Id, default));
        Assert.Contains("Laboratório", await catalog.ListarNomesAmbientesAsync(true, default));

        await Assert.ThrowsAsync<GmudOperacaoInvalidaException>(() =>
            repo.CriarComCatalogosAsync(Nova(dados), selecao, default));
        await Assert.ThrowsAsync<GmudOperacaoInvalidaException>(() =>
            repo.CriarComCatalogosAsync(Nova(dados), selecao with { AmbienteIds = [] }, default));

        await using var delete = _mysql.AbrirContexto();
        var toDelete = new GmudCatalogRepository(delete);
        var used = (await toDelete.ObterAsync(GmudCatalogKind.Ambiente, ambiente.Id, default))!;
        toDelete.Remover(used);
        await Assert.ThrowsAsync<ConflictException>(() => toDelete.SalvarAsync(default));
    }
}
