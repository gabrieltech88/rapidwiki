using Microsoft.EntityFrameworkCore;
using MySqlConnector;
using RapidWiki.Application.Exceptions;
using RapidWiki.Application.Gmuds;
using RapidWiki.Domain.Entities;
using RapidWiki.Domain.Enums;
using RapidWiki.Domain.Gmuds;

namespace RapidWiki.Infrastructure.Persistence.Repositories;

public sealed class GmudCatalogRepository(RapidWikiDbContext db) : IGmudCatalogRepository
{
    public async Task<IReadOnlyList<GmudTipoCatalogoDto>> ListarTiposAsync(CancellationToken ct) =>
        await db.Set<GmudTipoCatalogo>().AsNoTracking().OrderBy(item => item.Id)
            .Select(item => new GmudTipoCatalogoDto(item.Id, item.Nome, item.Descricao, item.Ativa)).ToListAsync(ct);

    public Task<GmudTipoCatalogo?> ObterTipoAsync(TipoGmud id, CancellationToken ct) =>
        db.Set<GmudTipoCatalogo>().SingleOrDefaultAsync(item => item.Id == id, ct);

    public async Task<IReadOnlyList<GmudDepartamentoDto>> ListarDepartamentosAsync(CancellationToken ct) =>
        await db.Departamentos.AsNoTracking().OrderBy(item => item.Nome)
            .Select(item => new GmudDepartamentoDto(item.Id, item.Nome)).ToListAsync(ct);

    public async Task<IReadOnlyList<GmudCatalogOption>> ListarAsync(GmudCatalogKind? tipo, bool apenasAtivos, CancellationToken ct) =>
        await db.Set<GmudCatalogOption>().AsNoTracking()
            .Where(item => (tipo == null || item.Tipo == tipo) && (!apenasAtivos || item.Ativa))
            .OrderBy(item => item.Nome).ToListAsync(ct);

    public async Task<IReadOnlyList<string>> ListarNomesAmbientesAsync(bool historico, CancellationToken ct)
    {
        var catalog = db.Set<GmudCatalogOption>()
            .Where(item => item.Tipo == GmudCatalogKind.Ambiente && (historico || item.Ativa))
            .Select(item => item.Nome);
        return await (historico ? catalog.Union(db.Set<GmudEnvironmentSelection>().Select(item => item.Nome)) : catalog)
            .OrderBy(nome => nome).ToListAsync(ct);
    }

    public Task<GmudCatalogOption?> ObterAsync(GmudCatalogKind tipo, Guid id, CancellationToken ct) =>
        db.Set<GmudCatalogOption>().SingleOrDefaultAsync(item => item.Id == id && item.Tipo == tipo, ct);

    public void Adicionar(GmudCatalogOption item) => db.Add(item);
    public void Remover(GmudCatalogOption item) => db.Remove(item);

    public async Task SalvarAsync(CancellationToken ct)
    {
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateConcurrencyException)
        {
            throw new ConflictException("A opção foi alterada. Atualize a lista e tente novamente.");
        }
        catch (DbUpdateException error) when (error.InnerException is MySqlException { ErrorCode: MySqlErrorCode.DuplicateKeyEntry })
        {
            throw new ConflictException("Já existe uma opção com esse nome neste catálogo.");
        }
        catch (DbUpdateException error) when (error.InnerException is MySqlException { ErrorCode: MySqlErrorCode.RowIsReferenced2 })
        {
            throw new ConflictException("A opção está em uso. Desative-a para preservar o histórico.");
        }
    }

    internal static async Task AplicarAsync(RapidWikiDbContext db, Gmud gmud, GmudCatalogSelection selection, CancellationToken ct)
    {
        var existing = gmud.AmbientesSelecionados.ToDictionary(item => item.AmbienteId);
        var desired = new Dictionary<Guid, string?>();
        if (selection.AmbienteIds is { } ids)
        {
            foreach (var id in ids)
                desired.TryAdd(id, null);
        }
        else
        {
            foreach (var name in selection.Nomes.Select(nome => nome?.Trim()).Where(nome => !string.IsNullOrEmpty(nome)).Distinct())
            {
                var saved = existing.Values.FirstOrDefault(item => item.Nome == name);
                var id = saved?.AmbienteId ?? await db.Set<GmudCatalogOption>().AsNoTracking()
                    .Where(item => item.Tipo == GmudCatalogKind.Ambiente && item.Nome == name && item.Ativa)
                    .Select(item => (Guid?)item.Id).SingleOrDefaultAsync(ct);
                if (id is null)
                    throw new GmudOperacaoInvalidaException("Um dos ambientes selecionados está indisponível.");
                desired.TryAdd(id.Value, name);
            }
        }

        var environments = new Dictionary<Guid, string>();
        foreach (var (id, name) in desired.OrderBy(item => item.Key))
        {
            if (existing.TryGetValue(id, out var saved))
            {
                environments.Add(id, saved.Nome);
                continue;
            }

            var option = await LockAsync(db, id, GmudCatalogKind.Ambiente, ct);
            if (name is not null && !string.Equals(name, option.Nome, StringComparison.OrdinalIgnoreCase))
                throw new GmudOperacaoInvalidaException("Um ambiente foi renomeado. Atualize a lista e selecione novamente.");
            environments.Add(id, option.Nome);
        }

        var sameFlags = gmud.HaveraIndisponibilidade == selection.HaveraIndisponibilidade &&
            gmud.ImpactaClientes == selection.ImpactaClientes;
        var impact = selection.ImpactoInformado ? selection.ImpactoId : sameFlags ? gmud.ImpactoOpcaoId : null;
        var impactName = impact is not null && impact == gmud.ImpactoOpcaoId && sameFlags ? gmud.ImpactoOpcaoNome : null;
        if (impact is { } impactId && impactName is null)
        {
            var option = await LockAsync(db, impactId, GmudCatalogKind.Impacto, ct);
            if (option.HaveraIndisponibilidade != selection.HaveraIndisponibilidade || option.ImpactaClientes != selection.ImpactaClientes)
                throw new GmudOperacaoInvalidaException("A opção de impacto não corresponde aos campos de indisponibilidade e clientes.");
            impactName = option.Nome;
        }

        gmud.RegistrarCatalogos(desired.Keys.Select(id => (id, environments[id])).ToArray(), impact, impactName);
    }

    private static async Task<GmudCatalogOption> LockAsync(RapidWikiDbContext db, Guid id, GmudCatalogKind tipo, CancellationToken ct)
    {
        var rows = await db.Set<GmudCatalogOption>().FromSqlInterpolated(
            $"SELECT * FROM GmudCatalogOptions WHERE Id = {id} FOR SHARE").AsNoTracking().ToListAsync(ct);
        return rows.SingleOrDefault() is { Ativa: true } item && item.Tipo == tipo
            ? item
            : throw new GmudOperacaoInvalidaException("Uma opção do catálogo está indisponível. Atualize a seleção.");
    }
}
