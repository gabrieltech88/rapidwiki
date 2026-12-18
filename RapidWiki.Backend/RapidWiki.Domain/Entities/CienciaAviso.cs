namespace RapidWiki.Domain.Entities;

public sealed record VersaoAviso(Guid AvisoId, int Numero, Guid EditorId, DateTime CriadaEm,
    string Titulo, string Conteudo, PrioridadeAviso Prioridade, bool RequerCiencia);

public sealed class CienciaAviso
{
    public Guid AvisoId { get; init; }
    public int Versao { get; init; }
    public Guid UsuarioId { get; init; }
    public DateTime? VisualizadaEm { get; private set; }
    public string? VisualizacaoIp { get; private set; }
    public string? VisualizacaoUserAgent { get; private set; }
    public DateTime? ConfirmadaEm { get; private set; }
    public string? ConfirmacaoIp { get; private set; }
    public string? ConfirmacaoUserAgent { get; private set; }

    public void Visualizar(DateTime data, string? ip, string? userAgent)
    {
        if (VisualizadaEm.HasValue)
            return;

        VisualizadaEm = data;
        VisualizacaoIp = ip;
        VisualizacaoUserAgent = userAgent;
    }

    public void Confirmar(DateTime data, string? ip, string? userAgent)
    {
        if (ConfirmadaEm.HasValue)
            return;

        ConfirmadaEm = data;
        ConfirmacaoIp = ip;
        ConfirmacaoUserAgent = userAgent;
    }
}
