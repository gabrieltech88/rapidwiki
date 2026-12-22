using Microsoft.EntityFrameworkCore;
using RapidWiki.Application.Common.Authorization;
using RapidWiki.Domain.Entities;

namespace RapidWiki.Infrastructure.Persistence.Repositories;

internal static class ContentAccessQuery
{
    internal static IQueryable<T> Visiveis<T>(this IQueryable<T> query, ContentAccess acesso, bool exigirDepartamento = true)
        where T : class, IConteudoDepartamental =>
        acesso.Global ? query : query.Where(c =>
            (c.NivelMinimo <= acesso.Nivel || c.AutorId == acesso.Id && c.RestritoPorId == acesso.Id) &&
            (!exigirDepartamento || c.Departamentos.Any(d => d.Usuarios.Any(u => u.Id == acesso.Id))));

    internal static IQueryable<Procedimento> Editaveis(this IQueryable<Procedimento> query, ContentAccess acesso,
        bool exigirDepartamento = true) =>
        acesso.PodeEditar ? query.Visiveis(acesso, exigirDepartamento) : query.Where(_ => false);

    internal static IQueryable<T> EditaveisPorAutoria<T>(this IQueryable<T> query, ContentAccess acesso, bool exigirDepartamento = true)
        where T : class, IConteudoDepartamental =>
        !acesso.PodeEditar ? query.Where(_ => false) : acesso.Global ? query : query.Visiveis(acesso, exigirDepartamento)
            .Where(c => (c.NivelAutor >= ContentAccess.Editor && c.NivelAutor <= acesso.Nivel) || c.AutorId == acesso.Id);
}
