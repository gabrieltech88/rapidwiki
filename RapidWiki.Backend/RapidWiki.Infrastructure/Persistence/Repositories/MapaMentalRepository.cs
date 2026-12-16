using RapidWiki.Application.Common.Authorization;
using Microsoft.EntityFrameworkCore;
using MySqlConnector;
using RapidWiki.Application.Interfaces;
using RapidWiki.Application.MapasMentais;
using RapidWiki.Domain.Entities;
using RapidWiki.Domain.Enums;

namespace RapidWiki.Infrastructure.Persistence.Repositories;

public sealed class MapaMentalRepository(RapidWikiDbContext context) : IMapaMentalRepository
{
    public Task<MapaMental?> ConsultarPublicadoAsync(Guid id, Guid? usuarioId, CancellationToken ct) =>
        Publicados(usuarioId).Include(m => m.Autor).Include(m => m.Departamentos)
            .FirstOrDefaultAsync(m => m.Id == id, ct);

    public Task<MapaMental?> ConsultarParaEdicaoAsync(Guid id, CancellationToken ct) =>
        context.MapasMentais.Include(m => m.Autor).Include(m => m.Departamentos)
            .Include(m => m.Rascunho!).ThenInclude(r => r.Departamentos)
            .AsSingleQuery()
            .FirstOrDefaultAsync(m => m.Id == id, ct);

    public async Task<PaginaMapasMentais> ListarAsync(ListarMapasMentais filtro, Guid? usuarioId, CancellationToken ct)
    {
        const int pageSize = 8;
        var search = filtro.Search;
        var departamentoId = filtro.DepartamentoId;
        var departamento = departamentoId.GetValueOrDefault();
        if (departamentoId.HasValue && usuarioId is { } usuario &&
            !await context.Departamentos.AnyAsync(d => d.Id == departamento && d.Usuarios.Any(u => u.Id == usuario), ct))
            return new PaginaMapasMentais([], filtro.Page, pageSize, 0);

        var offset = (filtro.Page - 1) * pageSize;
        if (filtro.Rascunhos)
        {
            var mapas = context.MapasMentais.AsNoTracking().Where(m => m.Rascunho != null);
            if (usuarioId is { } editor)
                mapas = mapas.Where(m =>
                    !m.Departamentos.Any(d => !d.Usuarios.Any(u => u.Id == editor)) &&
                    !m.Rascunho!.Departamentos.Any(d => !d.Usuarios.Any(u => u.Id == editor)));

            if (departamentoId.HasValue)
                mapas = mapas.Where(m => m.Rascunho!.Departamentos.Any(d => d.Id == departamento));
            if (!string.IsNullOrEmpty(search))
                mapas = mapas.Where(m => m.Rascunho!.Titulo.Contains(search) || m.Rascunho.Descricao.Contains(search));

            var totalRascunhos = await mapas.CountAsync(ct);
            var rascunhos = await mapas.OrderByDescending(m => m.Rascunho!.AtualizadoEm).ThenBy(m => m.Id)
                .Skip(offset).Take(pageSize)
                .Select(m => new ItemMapaMental(m.Id, m.Rascunho!.Titulo, m.Rascunho.Descricao,
                    new AutorMapaMental(m.AutorId, m.Autor.Nome), m.CriadoEm, m.Rascunho.AtualizadoEm, m.VersaoPublicada))
                .ToListAsync(ct);
            return new PaginaMapasMentais(rascunhos, filtro.Page, pageSize, totalRascunhos);
        }

        var publicados = Publicados(usuarioId);
        if (departamentoId.HasValue)
            publicados = publicados.Where(m => m.Departamentos.Any(d => d.Id == departamento));
        if (!string.IsNullOrEmpty(search))
            publicados = publicados.Where(m => m.Titulo!.Contains(search) || m.Descricao!.Contains(search));

        var total = await publicados.CountAsync(ct);
        var pagina = await publicados.OrderByDescending(m => m.PublicadoEm).ThenBy(m => m.Id)
            .Skip(offset).Take(pageSize)
            .Select(m => new ItemMapaMental(m.Id, m.Titulo!, m.Descricao!,
                new AutorMapaMental(m.AutorId, m.Autor.Nome), m.CriadoEm, m.PublicadoEm!.Value, m.VersaoPublicada))
            .ToListAsync(ct);
        return new PaginaMapasMentais(pagina, filtro.Page, pageSize, total);
    }

    private IQueryable<MapaMental> Publicados(Guid? usuarioId)
    {
        var mapas = context.MapasMentais.AsNoTracking().Where(m => m.PublicadoEm != null);
        return usuarioId is { } id
            ? mapas.Where(m => m.Departamentos.Any(d => d.Usuarios.Any(u => u.Id == id)))
            : mapas;
    }

    public async Task<IReadOnlyList<Departamento>> ObterDepartamentosAsync(IReadOnlyCollection<Guid> ids,
        CancellationToken ct) => await context.Departamentos.Where(d => ids.Contains(d.Id)).ToListAsync(ct);

    public Task<HashSet<Guid>> ObterDepartamentosDoUsuarioAsync(Guid usuarioId, CancellationToken ct) =>
        context.Departamentos.Where(d => d.Usuarios.Any(u => u.Id == usuarioId))
            .Select(d => d.Id).ToHashSetAsync(ct);

    public Task<HashSet<Guid>> ObterProcedimentosPublicadosAcessiveisAsync(Guid? usuarioId,
        IReadOnlyCollection<Guid> ids, CancellationToken ct)
    {
        if (ids.Count == 0) return Task.FromResult(new HashSet<Guid>());
        var procedimentos = context.Procedimentos.Where(p => ids.Contains(p.Id) && p.Status == StatusProcedimento.Publicado);
        if (usuarioId is { } id)
            procedimentos = procedimentos.Where(p => p.Departamentos.Any(d => d.Usuarios.Any(u => u.Id == id)));

        return procedimentos.Select(p => p.Id).ToHashSetAsync(ct);
    }

    public async Task AdicionarAsync(MapaMental mapa, CancellationToken ct)
    {
        context.MapasMentais.Add(mapa);
        await context.Entry(mapa).Reference(m => m.Autor).LoadAsync(ct);
    }

    public void Excluir(MapaMental mapa) => context.MapasMentais.Remove(mapa);

    public async Task<LeituraColaborativa?> LerSalaAsync(Guid mapaId, Guid? usuarioId, CancellationToken ct)
    {
        var membro = usuarioId.GetValueOrDefault();
        var sala = await context.MapasMentais.AsNoTracking().Where(m => m.Id == mapaId)
            .Select(m => new
            {
                m.Versao,
                RevisaoId = (Guid?)m.Rascunho!.Id,
                Autorizado = !usuarioId.HasValue || (
                    !m.Departamentos.Any(d => !d.Usuarios.Any(u => u.Id == membro)) &&
                    !m.Rascunho!.Departamentos.Any(d => !d.Usuarios.Any(u => u.Id == membro))),
                m.Rascunho!.Titulo,
                m.Rascunho!.Descricao,
                m.Rascunho!.Conteudo,
            }).SingleOrDefaultAsync(ct);

        if (sala is null) return null;
        var departamentos = sala.Autorizado && sala.RevisaoId.HasValue
            ? await context.MapasMentaisRascunhos.Where(r => r.MapaMentalId == mapaId && r.Id == sala.RevisaoId)
                .SelectMany(r => r.Departamentos.Select(d => d.Id)).ToArrayAsync(ct)
            : [];
        return new LeituraColaborativa(sala.RevisaoId, sala.Versao, sala.Autorizado,
            sala.Titulo, sala.Descricao, sala.Conteudo, departamentos);
    }

    public async Task<EditorColaborativo?> ObterEditorAsync(Guid usuarioId, CancellationToken ct)
    {
        var editor = await (from vinculo in context.UserRoles.AsNoTracking()
                            join papel in context.Roles on vinculo.RoleId equals papel.Id
                            join nivel in context.RoleClaims on papel.Id equals nivel.RoleId
                            join conta in context.Users on vinculo.UserId equals conta.Id
                            join perfil in context.Usuarios on conta.Id equals perfil.Id
                            where conta.Id == usuarioId && conta.EmailConfirmed &&
                                nivel.ClaimType == Permissions.LevelClaim &&
                                (papel.NormalizedName == "ADMIN" || nivel.ClaimValue == "editor" || nivel.ClaimValue == "gestor")
                            select new EditorColaborativo(perfil.Nome, papel.NormalizedName == "ADMIN")).SingleOrDefaultAsync(ct);
        return editor;
    }

    public Task<MapaMentalOperacao?> ObterOperacaoAsync(Guid mapa, Guid revisao, Guid operacao, CancellationToken ct) =>
        context.MapasMentaisOperacoes.AsNoTracking().FirstOrDefaultAsync(
            o => o.MapaMentalId == mapa && o.RevisaoId == revisao && o.Id == operacao, ct);

    public void RegistrarOperacao(MapaMentalOperacao operacao) => context.MapasMentaisOperacoes.Add(operacao);

    public async Task SalvarAsync(CancellationToken ct)
    {
        try
        {
            await context.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw MapaMentalException.Conflito();
        }
        catch (DbUpdateException erro) when (erro.InnerException is MySqlException
            { ErrorCode: MySqlErrorCode.DuplicateKeyEntry or MySqlErrorCode.NoReferencedRow2 })
        {
            // O MySQL pode rejeitar primeiro a inserção de uma revisão concorrente.
            var mapa = context.ChangeTracker.Entries<MapaMental>().Single();
            if (mapa.State != EntityState.Added)
            {
                var versaoAtual = await context.MapasMentais.AsNoTracking().Where(m => m.Id == mapa.Entity.Id)
                    .Select(m => (long?)m.Versao).SingleOrDefaultAsync(ct);
                if (versaoAtual != mapa.Property(m => m.Versao).OriginalValue)
                    throw MapaMentalException.Conflito();
            }

            throw;
        }
    }
}
