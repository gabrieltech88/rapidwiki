using MySqlConnector;
using Microsoft.Extensions.Configuration;

namespace RapidWiki.Infrastructure.Persistence;

public sealed class MySqlConnectivity(IConfiguration configuration)
{
    public async Task<bool> CheckAsync(CancellationToken stoppingToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(3));
        try
        {
            await using var connection = new MySqlConnection(configuration.GetConnectionString("DefaultConnection"));
            await connection.OpenAsync(timeout.Token);
            await using var command = new MySqlCommand("SELECT 1", connection) { CommandTimeout = 3 };
            return await command.ExecuteScalarAsync(timeout.Token) is not null;
        }
        catch (OperationCanceledException) when (!stoppingToken.IsCancellationRequested)
        {
            return false;
        }
        catch (Exception error) when (error is MySqlException or InvalidOperationException or ArgumentException or TimeoutException)
        {
            return false;
        }
    }
}
