using RapidWiki.Domain.Entities;

namespace RapidWiki.Application.Avisos;

public sealed record OrigemCiencia(string? Ip, string? UserAgent)
{
    public const int MaxIp = 45;
    public const int MaxUserAgent = 512;
}

public sealed record VersaoAvisoResumo(int Numero, string Titulo, PrioridadeAviso Prioridade, DateTime CriadaEm);
public sealed record CienciaIndividual(Guid UsuarioId, string Nome, DateTime? VisualizadaEm, DateTime? ConfirmadaEm);
public sealed record IndicadoresAviso(VersaoAvisoResumo Versao, string Conteudo, bool RequerCiencia, int Destinatarios,
    int Visualizacoes, int Confirmacoes, int Pendentes, decimal PercentualVisualizado, decimal? PercentualConfirmado,
    IReadOnlyList<CienciaIndividual> Pessoas, bool TemProxima);

public sealed record CienciaPorVersao(int Versao, DateTime? VisualizadaEm, DateTime? ConfirmadaEm);
public sealed record HistoricoCiencia(string Nome, IReadOnlyList<CienciaPorVersao> Versoes);
