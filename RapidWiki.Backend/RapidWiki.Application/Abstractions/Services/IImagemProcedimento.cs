namespace RapidWiki.Application.Interfaces;

public interface IImagemProcedimento
{
    Task RegistrarEnvioAsync(string nome, CancellationToken ct);
    Task VincularAsync(Guid procedimentoId, string conteudo, string? publicado, string? rascunho, CancellationToken ct);
    Task<bool> PodeLerAsync(string nome, CancellationToken ct);
}
