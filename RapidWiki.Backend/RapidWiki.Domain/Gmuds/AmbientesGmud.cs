namespace RapidWiki.Domain.Gmuds;

/// <summary>
/// Ambientes que uma GMUD pode afetar. A lista é fixa: incluir um ambiente novo exige alterar este arquivo.
/// </summary>
public static class AmbientesGmud
{
    public static readonly IReadOnlyList<string> Todos =
    [
        "COMERCIAL - PAGAMENTOS",
        "INFRAESTRUTURA - BACKBONE",
        "INFRAESTRUTURA - CLIENTES",
        "INFRAESTRUTURA - POP",
        "NOC - ATENDIMENTO",
        "REDE INTERNA - BASE",
        "REDE INTERNA - POP",
        "RESIDENCIAL - CLIENTES",
        "SERVIDORES",
        "SISTEMA - IXC",
        "SISTEMA - WEBCHAT",
        "SISTEMA - TIQUETAQUE",
        "SISTEMA - POWERBI",
        "SISTEMA - TRELLO",
        "SISTEMA - WIKI",
        "SISTEMA - ZABBIX"
    ];

    public static bool Existe(string ambiente) => Todos.Contains(ambiente);
}
