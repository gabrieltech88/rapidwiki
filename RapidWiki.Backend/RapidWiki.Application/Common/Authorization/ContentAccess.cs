using RapidWiki.Application.Interfaces;
using RapidWiki.Domain.Entities;

namespace RapidWiki.Application.Common.Authorization;

public readonly record struct ContentAccess(Guid Id, int Nivel)
{
    public const int Leitor = 0;
    public const int Editor = 1;
    public const int Gestor = 2;
    public const int Admin = 3;

    public bool Global => Nivel == Admin;
    public bool PodeEditar => Nivel >= Editor;

    public static ContentAccess From(ICurrentUser usuario) => new(usuario.Id,
        usuario.IsInRole(Roles.Admin) ? Admin : NivelDe(usuario.Nivel));

    public static int NivelDe(string? nivel) => nivel switch
    {
        "editor" => Editor,
        "gestor" => Gestor,
        _ => Leitor
    };

    public bool PodeEditarProcedimento(Procedimento procedimento) =>
        PodeEditar && (Global || Nivel >= procedimento.NivelMinimo ||
            procedimento.AutorId == Id && procedimento.RestritoPorId == Id);

    public bool PodeEditarConteudo(IConteudoDepartamental conteudo) =>
        Global || PodeEditar &&
        (Nivel >= conteudo.NivelMinimo || conteudo.AutorId == Id && conteudo.RestritoPorId == Id) &&
        (conteudo.NivelAutor >= Editor && Nivel >= conteudo.NivelAutor || conteudo.AutorId == Id);

    public bool PodeAlterarVisibilidade(IConteudoDepartamental conteudo) =>
        PodeEditarConteudo(conteudo) && Nivel >= conteudo.NivelRestricao;

    public void AlterarVisibilidade(IConteudoDepartamental conteudo, int nivel)
    {
        if (nivel is < Leitor or > Admin)
            throw new ArgumentException("Nível de visibilidade inválido.");
        if (nivel == conteudo.NivelMinimo)
            return;
        if (!PodeAlterarVisibilidade(conteudo) || nivel > Nivel)
            throw new UnauthorizedAccessException("Você não possui permissão para alterar esta visibilidade.");

        conteudo.NivelMinimo = nivel;
        conteudo.NivelRestricao = nivel == Leitor ? Leitor : Nivel;
        conteudo.RestritoPorId = nivel == Leitor ? null : Id;
    }

    public bool PodeAlterarDepartamentos(IReadOnlySet<Guid>? escopo, IEnumerable<Departamento> atuais,
        IEnumerable<Guid> novos)
    {
        if (Global) return true;
        if (escopo is null) return false;

        var ids = novos.ToHashSet();
        var alterados = atuais.Select(d => d.Id).ToHashSet();
        alterados.SymmetricExceptWith(ids);
        return ids.Overlaps(escopo) && escopo.IsSupersetOf(alterados);
    }
}
