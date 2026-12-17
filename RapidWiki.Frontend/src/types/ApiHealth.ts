export type HealthWindow = 1 | 24;

export interface RequestSummary {
    requests: number;
    clientErrors: number;
    clientErrorRate: number;
    serverErrors: number;
    serverErrorRate: number;
    averageMs: number | null;
    p95Ms: number | null;
}

export interface EndpointHealth {
    method: string;
    route: string;
    summary: RequestSummary;
    statusCodes: Record<string, number>;
}

export interface TrafficPoint {
    from: string;
    requests: number;
    clientErrors: number;
    serverErrors: number;
    averageCpuPercent: number | null;
    averageMemoryMiB: number | null;
    averageMs: number | null;
    p95Ms: number | null;
}

export interface ApiHealthSnapshot {
    from: string;
    to: string;
    uptimeSeconds: number;
    process: {
        cpuPercent: number | null;
        averageCpuPercent: number | null;
        memoryMiB: number | null;
        averageMemoryMiB: number | null;
        mySqlAvailable: boolean | null;
        sampledAt: string | null;
    };
    traffic: RequestSummary;
    endpoints: EndpointHealth[];
    history: TrafficPoint[];
}
