using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using RapidWiki.Domain.Entities;
using RapidWiki.Infrastructure.Services;

namespace RapidWiki.Infrastructure.Persistence;

public partial class RapidWikiDbContext
{
    internal const string EntidadeVinculoDepartamento = "DepartamentoUsuario";
    internal const string VersaoAdministrativa = "VersaoAdministrativa";
    private readonly Guid _operacaoAdministrativaId = Guid.NewGuid();

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        var registros = PrepararAuditoria();
        try
        {
            return base.SaveChanges(acceptAllChangesOnSuccess);
        }
        catch
        {
            DesanexarAuditoria(registros);
            throw;
        }
    }

    public override async Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        var registros = PrepararAuditoria();
        try
        {
            return await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
        }
        catch
        {
            DesanexarAuditoria(registros);
            throw;
        }
    }

    internal void AuditarRole(RoleDetails? antes, RoleDetails depois)
    {
        if (_currentUser?.IdAutenticado is { } atorId &&
            CriarRegistro(atorId, "Role", depois.Id, antes, depois) is { } registro)
            Add(registro);
    }

    private List<RegistroAuditoriaAdministrativa> PrepararAuditoria()
    {
        var pendentes = ChangeTracker.Entries()
            .Where(entry => entry.State is EntityState.Added or EntityState.Modified or EntityState.Deleted)
            .ToArray();

        var atorId = _currentUser?.IdAutenticado;
        var registros = new List<RegistroAuditoriaAdministrativa>();
        foreach (var entry in pendentes)
        {
            if (entry.Entity is AtividadeConteudo or DepartamentoDaAtividade && entry.State != EntityState.Added)
                throw new InvalidOperationException("Atividades de conteúdo são imutáveis.");

            if (entry.Entity is RegistroAuditoriaAdministrativa && entry.State != EntityState.Added)
                throw new InvalidOperationException("Registros de auditoria administrativa são imutáveis.");

            if (entry.State is EntityState.Added or EntityState.Modified &&
                entry.Entity is Departamento or CategoriaAviso or GmudCatalogOption)
                entry.Property(VersaoAdministrativa).CurrentValue = Guid.NewGuid();

            if (atorId is { } ator && ProjetarAlteracao(entry, ator) is { } registro)
                registros.Add(registro);
        }

        AddRange(registros);
        return registros;
    }

    private RegistroAuditoriaAdministrativa? ProjetarAlteracao(EntityEntry entry, Guid ator)
    {
        // As projeções selecionam apenas campos administrativos. Objetos completos do Identity
        // e valores de autenticação nunca são serializados.
        return entry.Entity switch
        {
            Departamento item => Projetar(entry, ator, "Departamento", item.Id,
                v => new { Nome = v.GetValue<string>(nameof(Departamento.Nome)) }),
            CategoriaAviso item => Projetar(entry, ator, "CategoriaAviso", item.Id,
                v => new
                {
                    Nome = v.GetValue<string>(nameof(CategoriaAviso.Nome)),
                    Ativa = v.GetValue<bool>(nameof(CategoriaAviso.Ativa))
                }),
            GmudCatalogOption item => Projetar(entry, ator, "CatalogoGmud", item.Id,
                v => new
                {
                    Tipo = v.GetValue<GmudCatalogKind>(nameof(GmudCatalogOption.Tipo)).ToString(),
                    Nome = v.GetValue<string>(nameof(GmudCatalogOption.Nome)),
                    Ativa = v.GetValue<bool>(nameof(GmudCatalogOption.Ativa)),
                    HaveraIndisponibilidade = v.GetValue<bool>(nameof(GmudCatalogOption.HaveraIndisponibilidade)),
                    ImpactaClientes = v.GetValue<bool>(nameof(GmudCatalogOption.ImpactaClientes))
                }),
            IdentityUserRole<Guid> vinculo => Projetar(entry, ator, "UsuarioRole", vinculo.UserId,
                v => new { RoleId = v.GetValue<Guid>(nameof(IdentityUserRole<Guid>.RoleId)) }),
            IdentityUser<Guid> conta => Projetar(entry, ator, "UsuarioStatus", conta.Id,
                v => new { Ativo = v.GetValue<bool>(nameof(IdentityUser<Guid>.EmailConfirmed)) }),
            Usuario usuario => Projetar(entry, ator, "UsuarioGerente", usuario.Id,
                v => new { Gerente = v.GetValue<bool>(nameof(Usuario.Gerente)) }),
            _ when entry.Metadata.Name == EntidadeVinculoDepartamento => Projetar(entry, ator, "UsuarioDepartamento",
                entry.CurrentValues.GetValue<Guid>("UsuariosId"),
                v => new { DepartamentoId = v.GetValue<Guid>("DepartamentosId") }),
            _ => null
        };
    }

    private RegistroAuditoriaAdministrativa? Projetar(EntityEntry entry, Guid ator, string recurso,
        Guid id, Func<PropertyValues, object> selecionar) =>
        CriarRegistro(ator, recurso, id,
            entry.State == EntityState.Added ? null : selecionar(entry.OriginalValues),
            entry.State == EntityState.Deleted ? null : selecionar(entry.CurrentValues));

    private RegistroAuditoriaAdministrativa? CriarRegistro(Guid ator, string recurso, Guid id, object? antes, object? depois)
    {
        var jsonAntes = antes is null ? null : JsonSerializer.Serialize(antes);
        var jsonDepois = depois is null ? null : JsonSerializer.Serialize(depois);
        if (jsonAntes == jsonDepois)
            return null;

        var operacao = antes is null ? "Criar" : depois is null ? "Excluir" : "Alterar";
        return new RegistroAuditoriaAdministrativa(_operacaoAdministrativaId, ator, DateTime.UtcNow,
            operacao, recurso, id, jsonAntes, jsonDepois);
    }

    private void DesanexarAuditoria(List<RegistroAuditoriaAdministrativa> registros)
    {
        foreach (var registro in registros)
            Entry(registro).State = EntityState.Detached;
    }
}
