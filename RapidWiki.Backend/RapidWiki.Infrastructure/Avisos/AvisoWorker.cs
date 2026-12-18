using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace RapidWiki.Infrastructure.Avisos;

internal sealed class AvisoWorker(IServiceScopeFactory scopes, ILogger<AvisoWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(30));
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var pendentes = await scope.ServiceProvider.GetRequiredService<AvisoRepository>().PendentesAsync(stoppingToken);
                foreach (var id in pendentes)
                {
                    try
                    {
                        await using var publicacao = scopes.CreateAsyncScope();
                        await publicacao.ServiceProvider.GetRequiredService<AvisoRepository>().PublicarAgendadoAsync(id, stoppingToken);
                    }
                    catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
                    {
                        logger.LogError(ex, "Falha ao processar publicação agendada do aviso {AvisoId}.", id);
                    }
                }
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogError(ex, "Falha ao consultar avisos agendados.");
            }
        }
    }
}
