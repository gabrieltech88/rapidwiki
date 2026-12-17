using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using RapidWiki.Application.Common.Authorization;
using RapidWiki.Application.Common.Dto;
using RapidWiki.Application.Gmuds;
using RapidWiki.Application.Interfaces;
using RapidWiki.Domain.Entities;

namespace RapidWiki.Infrastructure.Persistence.Repositories;

public class UsuarioRepository : IUsuarioRepository
{
    private readonly RapidWikiDbContext _context;

    public UsuarioRepository(RapidWikiDbContext context)
    {
        _context = context;
    }

    public async Task<Usuario> CreateAsync(Usuario entity)
    {
        await _context.Usuarios.AddAsync(entity);

        return entity;
    }
    public async Task<(IReadOnlyCollection<Usuario> Items, int TotalItems)> GetPagedAsync(int page, string? search, int pageSize, CancellationToken cancellationToken = default)
    {
        if (page < 1)
        {
            page = 1;
        }

        var query = _context.Usuarios.AsNoTracking().Include(usuario =>
                usuario.Departamentos
            )
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(usuario =>usuario.Nome.Contains(term));
        }

        var totalItems = await query.CountAsync(cancellationToken);
        var usuarios =await query.OrderBy(usuario =>usuario.Nome)
                .Skip(
                    (page - 1) *
                    pageSize
                )
                .Take(
                    pageSize
                )
                .ToListAsync(
                    cancellationToken
                );

        return (
            usuarios,
            totalItems
        );
    }

    public Task DeleteAsync(Guid id)
    {
        throw new NotImplementedException();
    }

    public Task<IEnumerable<Usuario>> GetAllAsync()
    {
        throw new NotImplementedException();
    }

    public async Task<Usuario?> GetByIdAsync(Guid id)
    {
        return await _context.Usuarios.Include(usuario => usuario.Departamentos)
            .FirstOrDefaultAsync(
                usuario => usuario.Id == id
            );
    }

    public async Task<Usuario?> GetForUpdateAsync(Guid id, CancellationToken cancellationToken)
    {
        // Serializa as alterações de vínculos antes da leitura da coleção.
        var rows = await _context.Usuarios.FromSqlInterpolated(
            $"SELECT * FROM Usuarios WHERE Id = {id} FOR UPDATE").ToListAsync(cancellationToken);
        var usuario = rows.SingleOrDefault();
        if (usuario is not null)
            await _context.Entry(usuario).Collection(item => item.Departamentos).LoadAsync(cancellationToken);
        return usuario;
    }

    public Task UpdateAsync(Usuario entity)
    {
        throw new NotImplementedException();
    }

    public async Task<IReadOnlyList<UsuarioGmudDto>> GetAtivosGmudAsync(CancellationToken cancellationToken = default)
    {
        var gestores = IdsGestores();
        var nivelGestor = IdsNivelGestor();

        return await UsuariosAtivos()
            .Join(_context.Users, usuario => usuario.Id, conta => conta.Id, (usuario, conta) => new { usuario, conta })
            .OrderBy(item => item.usuario.Nome)
            .Select(item => new UsuarioGmudDto(
                item.usuario.Id,
                item.usuario.Nome,
                gestores.Contains(item.usuario.Id),
                item.conta.Email ?? string.Empty,
                item.conta.PhoneNumber,
                nivelGestor.Contains(item.usuario.Id)))
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyCollection<Guid>> GetIdsGestoresAtivosAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken = default)
    {
        var gestores = IdsGestores();

        return await UsuariosAtivos()
            .Where(usuario => ids.Contains(usuario.Id) && gestores.Contains(usuario.Id))
            .Select(usuario => usuario.Id)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyCollection<Guid>> GetIdsNivelGestorAtivosAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken = default)
    {
        var nivelGestor = IdsNivelGestor();

        return await UsuariosAtivos()
            .Where(usuario => ids.Contains(usuario.Id) && nivelGestor.Contains(usuario.Id))
            .Select(usuario => usuario.Id)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyCollection<Guid>> GetIdsAtivosAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken = default)
    {
        return await UsuariosAtivos()
            .Where(usuario => ids.Contains(usuario.Id))
            .Select(usuario => usuario.Id)
            .ToListAsync(cancellationToken);
    }

    // Elegibilidade para validar GMUD. A marca Gerente é consultada separadamente.
    private IQueryable<Guid> IdsGestores() =>
        from vinculo in _context.UserRoles
        join perfil in _context.Roles on vinculo.RoleId equals perfil.Id
        join nivel in _context.RoleClaims on perfil.Id equals nivel.RoleId
        where nivel.ClaimType == Permissions.LevelClaim &&
              (perfil.NormalizedName == "ADMIN" || nivel.ClaimValue == "editor" || nivel.ClaimValue == "gestor") &&
              _context.RoleClaims.Any(permissao => permissao.RoleId == perfil.Id &&
                  permissao.ClaimType == Permissions.Claim && permissao.ClaimValue == Permissions.Gmuds.RegistrarValidacao)
        select vinculo.UserId;

    private IQueryable<Guid> IdsNivelGestor() =>
        from vinculo in _context.UserRoles
        join perfil in _context.Roles on vinculo.RoleId equals perfil.Id
        join nivel in _context.RoleClaims on perfil.Id equals nivel.RoleId
        where nivel.ClaimType == Permissions.LevelClaim && nivel.ClaimValue == "gestor"
        select vinculo.UserId;

    // O login ativo é representado por EmailConfirmed na conta Identity, como em AuthenticationService.
    private IQueryable<Usuario> UsuariosAtivos() =>
        _context.Usuarios
            .AsNoTracking()
            .Where(usuario => _context.Users.Any(conta => conta.Id == usuario.Id && conta.EmailConfirmed));
}
