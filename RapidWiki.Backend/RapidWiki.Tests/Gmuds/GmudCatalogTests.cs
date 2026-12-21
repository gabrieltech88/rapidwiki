using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using RapidWiki.Application.Common.Authorization;
using RapidWiki.Application.Exceptions;
using RapidWiki.Application.Gmuds;
using RapidWiki.Domain.Entities;
using RapidWiki.Domain.Enums;
using RapidWiki.Domain.Gmuds;
using RapidWiki.Infrastructure.Communication;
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
    public async Task MigrationPreservaTiposEstadosEHistoricoSemInferirDepartamentosOuGerarAvisos()
    {
        Guid normalId;
        Guid emergencialId;
        Guid adminId;
        Guid editorId;
        int historico;
        await using (var db = _mysql.AbrirContexto())
        {
            var normal = Aprovada();
            var emergencial = Nova(DadosEmergencial());
            emergencial.IniciarExecucao(AtorTecnico, "GMUD-2026-0002");
            var departamento = new Departamento("Departamento do solicitante");
            var solicitante = await db.Usuarios.SingleAsync(item => item.Id == Solicitante);
            solicitante.Departamentos.Add(departamento);
            var admin = new IdentityRole<Guid>(Roles.Admin) { Id = Guid.NewGuid(), NormalizedName = "ADMIN" };
            var editor = new IdentityRole<Guid>(Roles.Editor) { Id = Guid.NewGuid(), NormalizedName = "EDITOR" };
            db.AddRange(normal, emergencial, departamento, admin, editor);
            await db.SaveChangesAsync();
            normalId = normal.Id;
            emergencialId = emergencial.Id;
            adminId = admin.Id;
            editorId = editor.Id;
            historico = normal.Historico.Count + emergencial.Historico.Count;
            await db.GetService<IMigrator>().MigrateAsync("20261219190000_AddCategoriaAvisoAutomatico");
        }

        await using var migrated = _mysql.AbrirContexto();
        var migrator = migrated.GetService<IMigrator>();
        await migrator.MigrateAsync();
        await migrator.MigrateAsync();
        var repository = new GmudRepository(migrated);
        var saved = (await repository.GetCompletaAsync(normalId))!;
        var emergency = (await repository.GetCompletaAsync(emergencialId))!;
        Assert.Equal(TipoGmud.Normal, saved.Tipo);
        Assert.Equal(StatusGmud.Aprovada, saved.Status);
        Assert.Equal(TipoGmud.Emergencial, emergency.Tipo);
        Assert.Equal(StatusGmud.EmExecucao, emergency.Status);
        Assert.Empty(saved.DepartamentosImpactados);
        Assert.Empty(emergency.DepartamentosImpactados);
        Assert.Equal(historico, saved.Historico.Count + emergency.Historico.Count);
        Assert.Empty(await migrated.Set<OutboxEvent>().ToListAsync());

        var permissoes = migrated.RoleClaims.Where(item => item.ClaimType == Permissions.Claim &&
            item.ClaimValue == Permissions.Administracao.GerenciarTiposGmud);
        Assert.Equal(adminId, Assert.Single(await permissoes.Select(item => item.RoleId).ToListAsync()));
        Assert.False(await permissoes.AnyAsync(item => item.RoleId == editorId));

        var catalog = new GmudCatalogRepository(migrated);
        await new StatusTipoGmudHandler(catalog).Handle(new(TipoGmud.Emergencial, false), default);
        await repository.ConfirmarTransicaoAsync(emergencialId, gmud =>
        {
            gmud.AprovarEmergencial(AtorGerente, null);
            foreach (var passo in gmud.Passos)
                gmud.RegistrarStatusPasso(AtorTecnico, passo.Id, StatusPassoGmud.Feito);
            foreach (var comunicacao in gmud.Comunicacoes)
                gmud.RegistrarEnvioComunicacao(AtorTecnico, comunicacao.Id, true);
            gmud.EncerrarExecucao(AtorTecnico, DateTime.UtcNow, ResultadoGmud.Sucesso, null);
            gmud.RegistrarAvaliacao(AtorValidadorA, StatusAvaliacao.SemRessalvas, "Execução confirmada.");
            return Task.CompletedTask;
        }, default);
        Assert.Equal(StatusGmud.Concluida, emergency.Status);

        var correcao = new Gmud(Solicitante, DadosValidos(), emergency);
        await repository.CriarComCatalogosAsync(correcao,
            new(null, null, false, correcao.AmbientesAfetados, true, true), default);
        Assert.Equal(emergencialId, correcao.GmudOrigemId);
        Assert.Equal(TipoGmud.Normal, correcao.Tipo);
        Assert.Empty(correcao.DepartamentosImpactados);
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
