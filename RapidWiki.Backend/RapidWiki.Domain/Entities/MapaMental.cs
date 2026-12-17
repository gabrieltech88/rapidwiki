namespace RapidWiki.Domain.Entities;

public class MapaMental : IConteudoDepartamental
{
    public int NivelAutor { get; set; }
    public int NivelMinimo { get; set; }
    public int NivelRestricao { get; set; }
    public Guid? RestritoPorId { get; set; }

    public Guid Id { get; private set; }
    public Guid AutorId { get; private set; }
    public Usuario Autor { get; private set; } = null!;
    public DateTime CriadoEm { get; private set; }
    public DateTime? PublicadoEm { get; private set; }
    public string? Titulo { get; private set; }
    public string? Descricao { get; private set; }
    public string? ConteudoPublicado { get; private set; }
    public long VersaoPublicada { get; private set; }
    public long Versao { get; private set; }
    public ICollection<Departamento> Departamentos { get; private set; } = [];
    public MapaMentalRascunho? Rascunho { get; private set; }

    private MapaMental() { }

    public MapaMental(Guid autorId, string titulo, string descricao, string conteudo,
        IReadOnlyCollection<Departamento> departamentos, DateTime agora)
    {
        Id = Guid.NewGuid();
        AutorId = autorId;
        CriadoEm = agora;
        Versao = 1;
        Rascunho = new MapaMentalRascunho(Id, autorId, titulo, descricao, conteudo, departamentos, agora);
    }

    public void IniciarRevisao(Guid editorId, DateTime agora)
    {
        if (VersaoPublicada == 0 || Rascunho is not null)
            throw new InvalidOperationException("O mapa não pode iniciar outra revisão.");

        Rascunho = new MapaMentalRascunho(Id, editorId, Titulo!, Descricao!, ConteudoPublicado!,
            Departamentos, agora);
        Versao++;
    }

    public void AtualizarRascunho(Guid editorId, string titulo, string descricao, string conteudo,
        IReadOnlyCollection<Departamento> departamentos, DateTime agora)
    {
        var rascunho = Rascunho ?? throw new InvalidOperationException("O mapa não possui revisão ativa.");
        rascunho.Atualizar(editorId, titulo, descricao, conteudo, departamentos, agora);
        Versao++;
    }

    public void AtualizarConteudoRascunho(Guid editorId, string conteudo, DateTime agora)
    {
        var rascunho = Rascunho ?? throw new InvalidOperationException("O mapa não possui revisão ativa.");
        rascunho.AtualizarConteudo(editorId, conteudo, agora);
        Versao++;
    }

    public void Publicar(DateTime agora)
    {
        var rascunho = Rascunho ?? throw new InvalidOperationException("O mapa não possui revisão ativa.");
        Titulo = rascunho.Titulo;
        Descricao = rascunho.Descricao;
        ConteudoPublicado = rascunho.Conteudo;
        Departamentos.Clear();
        foreach (var departamento in rascunho.Departamentos)
            Departamentos.Add(departamento);

        PublicadoEm = agora;
        VersaoPublicada++;
        Versao++;
        Rascunho = null;
    }

    public void DescartarRevisao()
    {
        if (VersaoPublicada == 0 || Rascunho is null)
            throw new InvalidOperationException("O mapa não possui revisão de uma versão publicada.");

        Rascunho = null;
        Versao++;
    }
}
