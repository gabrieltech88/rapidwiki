using System.Globalization;
using Serilog.Core;
using Serilog.Events;
using Serilog.Formatting;

namespace RapidWiki.Api.Logging;

internal sealed class DailyLogFile(string directory, ITextFormatter formatter, TextWriter diagnostics, TimeProvider clock)
    : ILogEventSink
{
    private static readonly TimeSpan RetryDelay = TimeSpan.FromMinutes(1);
    private static readonly UnixFileMode OwnerFileMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
    private readonly object _gate = new();
    private long? _failureTimestamp;

    public void Emit(LogEvent entry)
    {
        lock (_gate)
        {
            if (_failureTimestamp is { } failure && clock.GetElapsedTime(failure) < RetryDelay)
                return;

            try
            {
                Append(entry);
                _failureTimestamp = null;
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
            {
                _failureTimestamp = clock.GetTimestamp();
                diagnostics.WriteLine($"RapidWiki: falha na gravação do log diário ({error.GetType().Name}). Nova tentativa após um minuto, ao receber outro evento.");
            }
        }
    }

    private void Append(LogEvent entry)
    {
        var options = new FileStreamOptions
        {
            Mode = FileMode.Append,
            Access = FileAccess.Write,
            Share = FileShare.Read
        };

        if (OperatingSystem.IsWindows())
        {
            Directory.CreateDirectory(directory);
        }
        else
        {
            Directory.CreateDirectory(directory, OwnerFileMode | UnixFileMode.UserExecute);
            options.UnixCreateMode = OwnerFileMode;
        }

        // Date in the service's local time zone, with an invariant file name.
        var date = entry.Timestamp.ToLocalTime().ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        using var writer = new StreamWriter(Path.Combine(directory, $"rapidwiki-{date}.log"), options);
        formatter.Format(entry, writer);
    }
}
