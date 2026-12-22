namespace RapidWiki.Api.Observability;

public sealed class ApiHealthMetrics(TimeProvider clock)
{
    internal const int MaxEndpointsPerBucket = 128;
    internal const int MaxStatusCodesPerEndpoint = 16;
    private const int BucketSeconds = 300;
    private const int BucketCount = 24 * 60 * 60 / BucketSeconds;

    private static readonly EndpointKey Overflow = new("—", "(outras rotas)");
    private readonly object _gate = new();
    private readonly Bucket?[] _buckets = new Bucket[BucketCount];
    private readonly DateTimeOffset _startedAt = clock.GetUtcNow();
    private readonly long _startedTimestamp = clock.GetTimestamp();
    private ProcessSample? _latest;

    internal void RecordRequest(string method, string route, int statusCode, double? elapsedMs)
    {
        lock (_gate)
        {
            var bucket = GetOrCreateBucket(clock.GetUtcNow());
            var key = new EndpointKey(method, route);
            if (!bucket.Endpoints.TryGetValue(key, out var counts))
            {
                if (bucket.Endpoints.Count >= MaxEndpointsPerBucket - 1)
                    key = Overflow;
                if (!bucket.Endpoints.TryGetValue(key, out counts))
                    bucket.Endpoints.Add(key, counts = new EndpointCounters());
            }

            counts.Timing.Add(statusCode, elapsedMs);
            if (!counts.StatusCodes.ContainsKey(statusCode) && counts.StatusCodes.Count >= MaxStatusCodesPerEndpoint - 1)
                statusCode = 0;

            counts.AddStatus(statusCode, 1);
        }
    }

    internal void RecordProcess(double? cpuPercent, double memoryMiB, bool mysqlAvailable)
    {
        lock (_gate)
        {
            var now = clock.GetUtcNow();
            var bucket = GetOrCreateBucket(now);
            bucket.MemoryTotal += memoryMiB;
            bucket.MemorySamples++;

            if (cpuPercent is { } cpu)
            {
                bucket.CpuTotal += cpu;
                bucket.CpuSamples++;
            }

            _latest = new ProcessSample(cpuPercent, memoryMiB, mysqlAvailable, now);
        }
    }

    internal ApiHealthSnapshot Read(int hours)
    {
        var endpoints = new Dictionary<EndpointKey, EndpointCounters>();
        var history = new List<TrafficPoint>();
        var totals = new RequestCounters();
        var cpuTotal = 0d;
        var cpuSamples = 0L;
        var memoryTotal = 0d;
        var memorySamples = 0L;
        ProcessSample? latest;
        DateTimeOffset from;
        DateTimeOffset now;
        double uptime;

        lock (_gate)
        {
            now = clock.GetUtcNow();
            uptime = clock.GetElapsedTime(_startedTimestamp).TotalSeconds;
            var last = BucketNumber(now);
            var first = Math.Max(BucketNumber(_startedAt), last - hours * 3600 / BucketSeconds + 1);
            from = DateTimeOffset.FromUnixTimeSeconds(first * BucketSeconds);
            if (from < _startedAt)
                from = _startedAt;

            for (var number = first; number <= last; number++)
            {
                var at = DateTimeOffset.FromUnixTimeSeconds(number * BucketSeconds);
                if (_buckets[number % BucketCount] is not { } bucket || bucket.Number != number)
                {
                    history.Add(new TrafficPoint(at, 0, 0, 0, null, null, null, null));
                    continue;
                }

                var interval = new RequestCounters();

                foreach (var (key, counts) in bucket.Endpoints)
                {
                    if (!endpoints.TryGetValue(key, out var aggregate))
                        endpoints.Add(key, aggregate = new EndpointCounters());

                    aggregate.Timing.Merge(counts.Timing);
                    foreach (var (status, count) in counts.StatusCodes)
                        aggregate.AddStatus(status, count);

                    interval.Merge(counts.Timing);
                }

                cpuTotal += bucket.CpuTotal;
                cpuSamples += bucket.CpuSamples;
                memoryTotal += bucket.MemoryTotal;
                memorySamples += bucket.MemorySamples;

                var summary = interval.Summarize();
                history.Add(new TrafficPoint(at, summary.Requests, summary.ClientErrors, summary.ServerErrors,
                    Average(bucket.CpuTotal, bucket.CpuSamples), Average(bucket.MemoryTotal, bucket.MemorySamples),
                    summary.AverageMs, summary.P95Ms));
            }

            latest = _latest;
        }

        var rows = endpoints.Select(pair =>
        {
            totals.Merge(pair.Value.Timing);
            return new EndpointHealth(pair.Key.Method, pair.Key.Route, pair.Value.Timing.Summarize(), pair.Value.StatusCodes);
        }).OrderByDescending(endpoint => endpoint.Summary.Requests)
            .ThenBy(endpoint => endpoint.Route, StringComparer.Ordinal)
            .ThenBy(endpoint => endpoint.Method, StringComparer.Ordinal)
            .ToArray();

        return new ApiHealthSnapshot(from, now, uptime, new ProcessHealth(
            latest?.Cpu, Average(cpuTotal, cpuSamples), latest?.Memory, Average(memoryTotal, memorySamples),
            latest?.MySqlAvailable, latest?.At), totals.Summarize(), rows, history.ToArray());
    }

    private Bucket GetOrCreateBucket(DateTimeOffset now)
    {
        var number = BucketNumber(now);
        var index = number % BucketCount;
        if (_buckets[index] is not { } bucket || bucket.Number != number)
            _buckets[index] = bucket = new Bucket(number);

        return bucket;
    }

    private static long BucketNumber(DateTimeOffset at) => at.ToUnixTimeSeconds() / BucketSeconds;
    private static double? Average(double sum, long samples) => samples == 0 ? null : sum / samples;

    private readonly record struct EndpointKey(string Method, string Route);
    private sealed record ProcessSample(double? Cpu, double Memory, bool MySqlAvailable, DateTimeOffset At);

    private sealed class Bucket(long number)
    {
        public long Number { get; } = number;
        public Dictionary<EndpointKey, EndpointCounters> Endpoints { get; } = [];
        public double CpuTotal { get; set; }
        public long CpuSamples { get; set; }
        public double MemoryTotal { get; set; }
        public long MemorySamples { get; set; }
    }

    private sealed class EndpointCounters
    {
        public RequestCounters Timing { get; } = new();
        public Dictionary<int, long> StatusCodes { get; } = [];

        public void AddStatus(int code, long count) => StatusCodes[code] = StatusCodes.GetValueOrDefault(code) + count;
    }
}
