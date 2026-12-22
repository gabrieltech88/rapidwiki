using System.Diagnostics.CodeAnalysis;
using RapidWiki.Domain.Enums;

namespace RapidWiki.Domain.Entities;

public class Procedimento : IConteudoDepartamental
{
    public int NivelAutor { get; set; }
    public int NivelMinimo { get; set; }
    public int NivelRestricao { get; set; }
    public Guid? RestritoPorId { get; set; }

    public Guid Id { get; set; }

    required public string Titulo { get; set; }

    required public Guid AutorId { get; set; }

    required public Usuario Autor { get; set; }

    public Guid? AtualizadoPorId { get; private set; }

    public Usuario? AtualizadoPor { get; private set; }

    required public string Descricao { get; set; }

    required public ICollection<Departamento> Departamentos { get; set; } = [];

    public ProcedimentoRascunho? Rascunho { get; private set; }

    public DateTime CriadoEm { get; private set; }

    public DateTime AtualizadoEm { get; private set; }

    required public string Conteudo { get; set; }

    public StatusProcedimento Status { get; set; }


    private Procedimento()
    {
        Id = Guid.NewGuid();
        CriadoEm = DateTime.UtcNow;
        AtualizadoEm = DateTime.UtcNow;
    }


    public long Versao { get; private set; }
    public long NumeroPublicacao { get; private set; }

    public void RegistrarPublicacao() => NumeroPublicacao++;


    public void RegistrarAlteracaoDeRevisao() => Versao++;

    public void Atualizar(
        string titulo,
        string descricao,
        string conteudo,
        StatusProcedimento status,
        IEnumerable<Departamento> departamentos,
        Guid atualizadoPorId)
    {
        Titulo = titulo;
        Descricao = descricao;
        Conteudo = conteudo;
        Status = status;

        Departamentos.Clear();

        foreach (var departamento in departamentos)
        {
            Departamentos.Add(departamento);
        }

        AtualizadoPorId = atualizadoPorId;

        AtualizadoEm = DateTime.UtcNow;
        Versao++;
    }


    [SetsRequiredMembers]
    public Procedimento(
        string titulo,
        Guid autorId,
        Usuario autor,
        StatusProcedimento status,
        string descricao,
        ICollection<Departamento> departamentos,
        string conteudo)
    {
        Id = Guid.NewGuid();

        Titulo = titulo;

        AutorId = autorId;
        Autor = autor;

        AtualizadoPorId = autorId;

        Descricao = descricao;

        Departamentos = departamentos;

        Conteudo = conteudo;

        Status = status;

        CriadoEm = DateTime.UtcNow;
        AtualizadoEm = DateTime.UtcNow;
    }
}