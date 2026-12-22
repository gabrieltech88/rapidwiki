using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace RapidWiki.Infrastructure.Avisos;

internal sealed class AvisoWorker(IServiceScopeFactory scopes, ILogger<AvisoWorker> logger, TimeProvider clock) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var proximaLimpeza = DateTimeOffset.MinValue;
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(30));
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var repository = scope.ServiceProvider.GetRequiredService<AvisoRepository>();
                var pendentes = await repository.PendentesAsync(stoppingToken);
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
                if (clock.GetUtcNow() >= proximaLimpeza)
                {
                    await repository.LimparMetadadosCienciaAsync(stoppingToken);
                    proximaLimpeza = clock.GetUtcNow().AddDays(1);
                }
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogError(ex, "Falha no processamento em segundo plano dos avisos.");
            }
        }
    }
}
