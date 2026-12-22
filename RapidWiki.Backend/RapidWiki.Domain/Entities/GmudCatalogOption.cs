using RapidWiki.Domain.Gmuds;

namespace RapidWiki.Domain.Entities;

public enum GmudCatalogKind
{
    Ambiente = 1,
    Impacto = 2
}

public sealed class GmudCatalogOption
{
    public const int NomeMaximo = 120;
    public Guid Id { get; private set; }
    public GmudCatalogKind Tipo { get; private set; }
    public string Nome { get; private set; } = string.Empty;
    public bool Ativa { get; private set; }
    public bool HaveraIndisponibilidade { get; private set; }
    public bool ImpactaClientes { get; private set; }

    private GmudCatalogOption() { }

    public GmudCatalogOption(GmudCatalogKind tipo, string nome, bool indisponibilidade, bool clientes)
    {
        Id = Guid.NewGuid();
        Tipo = tipo;
        Ativa = true;
        Atualizar(nome, indisponibilidade, clientes);
    }

    public void Atualizar(string nome, bool indisponibilidade, bool clientes)
    {
        var valor = nome.Trim();
        if (valor.Length is 0 or > NomeMaximo || valor.Any(char.IsControl))
            throw new GmudOperacaoInvalidaException("Informe um nome válido para a opção.");

        Nome = valor;
        HaveraIndisponibilidade = Tipo == GmudCatalogKind.Impacto && indisponibilidade;
        ImpactaClientes = Tipo == GmudCatalogKind.Impacto && clientes;
    }

    public void DefinirStatus(bool ativa) => Ativa = ativa;
}

public sealed class GmudEnvironmentSelection
{
    public Guid GmudId { get; private set; }
    public Guid AmbienteId { get; private set; }
    public string Nome { get; private set; } = string.Empty;

    private GmudEnvironmentSelection() { }
    internal GmudEnvironmentSelection(Guid id, string nome) => (AmbienteId, Nome) = (id, nome);
}
