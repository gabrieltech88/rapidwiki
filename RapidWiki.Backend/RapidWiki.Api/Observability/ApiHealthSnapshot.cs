namespace RapidWiki.Api.Observability;

public sealed record ApiHealthSnapshot(
    DateTimeOffset From, DateTimeOffset To, double UptimeSeconds,
    ProcessHealth Process, RequestSummary Traffic, EndpointHealth[] Endpoints, TrafficPoint[] History);

public sealed record ProcessHealth(
    double? CpuPercent, double? AverageCpuPercent, double? MemoryMiB, double? AverageMemoryMiB,
    bool? MySqlAvailable, DateTimeOffset? SampledAt);

public sealed record RequestSummary(long Requests, long ClientErrors, long ServerErrors, double? AverageMs, double? P95Ms)
{
    public double ClientErrorRate => Requests == 0 ? 0 : 100d * ClientErrors / Requests;
    public double ServerErrorRate => Requests == 0 ? 0 : 100d * ServerErrors / Requests;
}

public sealed record EndpointHealth(
    string Method, string Route, RequestSummary Summary, IReadOnlyDictionary<int, long> StatusCodes);

public sealed record TrafficPoint(
    DateTimeOffset From, long Requests, long ClientErrors, long ServerErrors,
    double? AverageCpuPercent, double? AverageMemoryMiB, double? AverageMs, double? P95Ms);
