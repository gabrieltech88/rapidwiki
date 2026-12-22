namespace RapidWiki.Api.Observability;

internal sealed class RequestCounters
{
    private static readonly double[] LatencyBoundsMs =
        [5, 10, 20, 35, 50, 75, 100, 150, 250, 350, 500, 750, 1_000, 1_500, 2_500, 5_000, 10_000, 30_000, 60_000, 120_000];

    private readonly long[] _latencies = new long[LatencyBoundsMs.Length + 1];
    private long _measured;
    private double _elapsedMs;
    private double _maxMs;

    public long Requests { get; private set; }
    public long ClientErrors { get; private set; }
    public long ServerErrors { get; private set; }

    public void Add(int statusCode, double? elapsedMs)
    {
        Requests++;
        if (statusCode is >= 400 and < 500) ClientErrors++;
        if (statusCode is >= 500 and < 600) ServerErrors++;

        if (elapsedMs is not { } duration)
            return;

        var bin = Array.BinarySearch(LatencyBoundsMs, duration);
        _latencies[bin >= 0 ? bin : ~bin]++;
        _measured++;
        _elapsedMs += duration;
        _maxMs = Math.Max(_maxMs, duration);
    }

    public void Merge(RequestCounters other)
    {
        Requests += other.Requests;
        ClientErrors += other.ClientErrors;
        ServerErrors += other.ServerErrors;
        _measured += other._measured;
        _elapsedMs += other._elapsedMs;
        _maxMs = Math.Max(_maxMs, other._maxMs);
        for (var index = 0; index < _latencies.Length; index++)
            _latencies[index] += other._latencies[index];
    }

    public RequestSummary Summarize() =>
        new(Requests, ClientErrors, ServerErrors, _measured == 0 ? null : _elapsedMs / _measured, Percentile95());

    private double? Percentile95()
    {
        if (_measured == 0)
            return null;

        var rank = (long)Math.Ceiling(_measured * 0.95);
        for (var index = 0; index < LatencyBoundsMs.Length; index++)
        {
            rank -= _latencies[index];
            if (rank <= 0)
                return Math.Min(LatencyBoundsMs[index], _maxMs);
        }

        return _maxMs;
    }
}
