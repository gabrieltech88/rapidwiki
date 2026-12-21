using System.Data;
using Microsoft.EntityFrameworkCore;
using MySqlConnector;
using RapidWiki.Application.Common.Authorization;
using RapidWiki.Application.Exceptions;
using RapidWiki.Application.ProcedimentoAprovacoes;
using RapidWiki.Domain.Entities;

namespace RapidWiki.Infrastructure.Persistence.Repositories;

internal sealed class ProcedimentoAprovacaoRepository(RapidWikiDbContext db) : IProcedimentoAprovacaoRepository
{
    public Task<ProcedimentoAprovacao?> ObterAsync(Guid procedimentoId, long versao, CancellationToken ct) =>
        db.Set<ProcedimentoAprovacao>().Include(a => a.Aprovacoes)
            .SingleOrDefaultAsync(a => a.ProcedimentoId == procedimentoId && a.Versao == versao, ct);

    public void Adicionar(ProcedimentoAprovacao aprovacao) => db.Add(aprovacao);

    public async Task<IReadOnlyList<GestorDaRevisao>> GestoresAsync(IReadOnlyCollection<Guid> departamentos,
        CancellationToken ct)
    {
        var linhas = await (from perfil in db.Usuarios
                            join conta in db.Users on perfil.Id equals conta.Id
                            join vinculo in db.UserRoles on conta.Id equals vinculo.UserId
                            join papel in db.Roles on vinculo.RoleId equals papel.Id
                            from departamento in perfil.Departamentos.DefaultIfEmpty()
                            join aprovacao in db.RoleClaims on vinculo.RoleId equals aprovacao.RoleId
                            join edicao in db.RoleClaims on vinculo.RoleId equals edicao.RoleId
                            where conta.EmailConfirmed && conta.SecurityStamp != null &&
                                (papel.NormalizedName == "ADMIN" ||
                                    departamento != null && departamentos.Contains(departamento.Id) &&
                                    db.RoleClaims.Any(c => c.RoleId == vinculo.RoleId &&
                                        c.ClaimType == Permissions.LevelClaim && c.ClaimValue == "gestor")) &&
                                aprovacao.ClaimType == Permissions.Claim && aprovacao.ClaimValue == Permissions.Procedimentos.Aprovar &&
                                edicao.ClaimType == Permissions.Claim && edicao.ClaimValue == Permissions.Procedimentos.ConsultarEdicao
                            select new
                            {
                                conta.Id, vinculo.RoleId, conta.SecurityStamp, Admin = papel.NormalizedName == "ADMIN",
                                DepartamentoId = departamento == null ? (Guid?)null : departamento.Id,
                                AprovacaoId = aprovacao.Id, EdicaoId = edicao.Id
                            })
                            .ToListAsync(ct);
        return linhas.GroupBy(l => new { l.Id, l.RoleId, l.SecurityStamp, l.AprovacaoId, l.EdicaoId, l.Admin }).Select(g =>
            new GestorDaRevisao(g.Key.Id, g.Key.RoleId, $"{g.Key.SecurityStamp}:{g.Key.AprovacaoId}:{g.Key.EdicaoId}",
                (g.Key.Admin ? departamentos : g.Select(l => l.DepartamentoId!.Value)).ToHashSet(), g.Key.Admin)).ToArray();
    }

    public async Task<ContentAccess?> AcessoAsync(Guid usuarioId, string permissao, CancellationToken ct)
    {
        var role = await (from conta in db.Users
                          join vinculo in db.UserRoles on conta.Id equals vinculo.UserId
                          join papel in db.Roles on vinculo.RoleId equals papel.Id
                          join nivel in db.RoleClaims on papel.Id equals nivel.RoleId
                          where conta.Id == usuarioId && conta.EmailConfirmed && nivel.ClaimType == Permissions.LevelClaim &&
                              db.RoleClaims.Any(c => c.RoleId == papel.Id && c.ClaimType == Permissions.Claim &&
                                  c.ClaimValue == permissao)
                          select new { papel.NormalizedName, Nivel = nivel.ClaimValue }).SingleOrDefaultAsync(ct);
        return role is null ? null : new ContentAccess(usuarioId,
            role.NormalizedName == "ADMIN" ? ContentAccess.Admin : ContentAccess.NivelDe(role.Nivel));
    }

    public async Task<T> ExecutarAsync<T>(Guid id, Func<Task<T>> acao, CancellationToken ct)
    {
        await using var transacao = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        try
        {
            await db.Database.ExecuteSqlInterpolatedAsync($"SELECT Id FROM Procedimentos WHERE Id = {id} FOR UPDATE", ct);
            var resultado = await acao();
            await transacao.CommitAsync(ct);
            return resultado;
        }
        catch (Exception erro) when ((erro as MySqlException ?? erro.InnerException as MySqlException)?.ErrorCode is
            MySqlErrorCode.LockDeadlock or MySqlErrorCode.LockWaitTimeout)
        {
            throw new ConflictException("O procedimento ou as permissões mudaram durante a operação. Tente novamente.");
        }
    }
}
