import { useEffect, useState } from "react";
import { Navigate, useLocation, useSearchParams } from "react-router";
import { isAxiosError } from "axios";
import { getOperationError } from "@/api/operationError";
import { useTheme } from "@/contexts/ThemeContext";
import { Button, ButtonLink, Field, Input, Select } from "@/design-system/Controls";
import { DataTable } from "@/design-system/DataTable";
import { Badge, Callout, EmptyState } from "@/design-system/Feedback";
import { healthForPeriod } from "./healthPeriod";
import { adminBack } from "./adminNavigation";
import { useAuth } from "@/hooks/useAuth";
import { getApiHealth } from "@/services/apiHealthService";
import type { ApiHealthSnapshot, EndpointHealth, HealthWindow, TrafficPoint } from "@/types/ApiHealth";
import adminStyles from "./Admin.module.css";
import styles from "./ApiHealth.module.css";

const formatNumber = new Intl.NumberFormat("pt-BR", { maximumFractionDigits: 1 });
const formatTime = new Intl.DateTimeFormat("pt-BR", { hour: "2-digit", minute: "2-digit" });
const formatDate = new Intl.DateTimeFormat("pt-BR", { dateStyle: "short", timeStyle: "short" });
const refreshIntervalMs = 30_000;

function measure(value: number | null, unit: string) {
    return value === null ? "—" : `${formatNumber.format(value)}${unit}`;
}

function uptime(seconds: number) {
    const days = Math.floor(seconds / 86400);
    const hours = Math.floor(seconds / 3600) % 24;
    const minutes = Math.floor(seconds / 60) % 60;
    if (days > 0) return `${days}d ${hours}h ${minutes}min`;
    if (hours > 0) return `${hours}h ${minutes}min`;
    return minutes > 0 ? `${minutes}min` : `${Math.floor(seconds)}s`;
}

type LoadResult = { hours: HealthWindow; data?: ApiHealthSnapshot; error?: string };

function useHealthSnapshot(hours: HealthWindow, attempt: number) {
    const [result, setResult] = useState<LoadResult>();

    useEffect(() => {
        const request = new AbortController();
        let timer: ReturnType<typeof setTimeout>;
        async function refresh() {
            try {
                const data = await getApiHealth(hours, request.signal);
                if (!request.signal.aborted) setResult({ hours, data });
            } catch (error) {
                if (request.signal.aborted) return;
                const status = isAxiosError(error) ? error.response?.status : undefined;
                const denied = status === 401 || status === 403;
                const fallback = "API indisponível. Aguardando a próxima atualização.";
                setResult(previous => ({
                    hours,
                    data: denied ? undefined : healthForPeriod(previous, hours)?.data,
                    error: denied ? getOperationError(error, fallback) ?? fallback : fallback,
                }));
                if (denied) return;
            }
            if (!request.signal.aborted) timer = setTimeout(refresh, refreshIntervalMs);
        }

        void refresh();
        return () => {
            request.abort();
            clearTimeout(timer);
        };
    }, [hours, attempt]);

    return healthForPeriod(result, hours);
}

function chartPoints(history: TrafficPoint[], hours: HealthWindow) {
    if (hours === 1) return history;

    const groups = new Map<number, TrafficPoint>();
    for (const point of history) {
        const hour = Math.floor(Date.parse(point.from) / 3_600_000);
        const current = groups.get(hour);
        if (current) {
            current.requests += point.requests;
            current.clientErrors += point.clientErrors;
            current.serverErrors += point.serverErrors;
        } else {
            groups.set(hour, { ...point });
        }
    }
    return [...groups.values()];
}

function TrafficChart({ points, errors = false }: { points: TrafficPoint[]; errors?: boolean }) {
    const peak = Math.max(0, ...points.map(point => errors ? point.clientErrors + point.serverErrors : point.requests));
    return (
        <section className={styles.panel}>
            <h2>{errors ? "Erros HTTP" : "Volume de requisições"}</h2>
            {peak === 0 ? (
                <p className={styles.muted}>{errors ? "Nenhum erro HTTP no período." : "Nenhuma requisição no período."}</p>
            ) : (
                <>
                    {errors && <div className={styles.legend}>
                        <span className={styles.client}>● 4xx</span>
                        <span className={styles.server}>● 5xx</span>
                    </div>}
                    <div className={styles.chart} aria-hidden="true">
                        <div className={styles.axis}><span>{formatNumber.format(peak)}</span><span>0</span></div>
                        <div className={styles.columns}>
                            {points.map(point => (
                                <div key={point.from} className={styles.column}
                                    title={`${formatDate.format(new Date(point.from))} · ${errors
                                        ? `${point.clientErrors} 4xx · ${point.serverErrors} 5xx`
                                        : `${point.requests} requisições`}`}>
                                    {errors ? (
                                        <>
                                            <span className={styles.clientBar} style={{ height: `${point.clientErrors / peak * 100}%` }} />
                                            <span className={styles.serverBar} style={{ height: `${point.serverErrors / peak * 100}%` }} />
                                        </>
                                    ) : <span className={styles.volumeBar} style={{ height: `${point.requests / peak * 100}%` }} />}
                                </div>
                            ))}
                        </div>
                    </div>
                    <div className={styles.times} aria-hidden="true">
                        <time>{formatTime.format(new Date(points[0].from))}</time>
                        <time>{formatTime.format(new Date(points[points.length - 1].from))}</time>
                    </div>
                    <details className={styles.chartData}>
                        <summary>Ver dados do gráfico</summary>
                        <DataTable caption={errors ? "Amostras de erros HTTP" : "Amostras de requisições"}>
                                <thead><tr><th scope="col">Início</th>{errors
                                    ? <><th scope="col">4xx</th><th scope="col">5xx</th></>
                                    : <th scope="col">Requisições</th>}</tr></thead>
                                <tbody>{points.map(point => (
                                    <tr key={point.from}>
                                        <th scope="row">{formatDate.format(new Date(point.from))}</th>
                                        {errors ? <><td>{point.clientErrors}</td><td>{point.serverErrors}</td></>
                                            : <td>{point.requests}</td>}
                                    </tr>
                                ))}</tbody>
                        </DataTable>
                    </details>
                </>
            )}
        </section>
    );
}

type MetricSeries = { label: string; field: "averageCpuPercent" | "averageMemoryMiB" | "averageMs" | "p95Ms" };

function MetricChart({ points, title, unit, series }: {
    points: TrafficPoint[];
    title: string;
    unit: string;
    series: MetricSeries[];
}) {
    const values = points.flatMap(point => series.map(item => point[item.field])).filter(value => value != null);
    const peak = Math.max(1, ...values);
    return (
        <section className={styles.panel}>
            <h2>{title}</h2>
            {values.length === 0 ? <p className={styles.muted}>Sem amostras no período.</p> : (
                <>
                    <div className={styles.legend}>{series.map((item, index) => (
                        <span key={item.field} className={index === 0 ? styles.metricPrimary : styles.metricSecondary}>
                            ● {item.label}
                        </span>
                    ))}</div>
                    <div className={styles.chart} aria-hidden="true">
                        <div className={styles.axis}><span>{measure(peak, unit)}</span><span>0</span></div>
                        <div className={`${styles.columns} ${styles.metricColumns}`}>
                            {points.map(point => (
                                <div key={point.from} className={styles.metricColumn}
                                    title={`${formatDate.format(new Date(point.from))} · ${series.map(item =>
                                        `${item.label} ${measure(point[item.field] ?? null, unit)}`).join(" · ")}`}>
                                    {series.map((item, index) => {
                                        const value = point[item.field];
                                        return <span key={item.field}
                                            className={index === 0 ? styles.volumeBar : styles.metricBar}
                                            style={{ height: value == null ? 0 : `max(1px, ${100 * value / peak}%)` }} />;
                                    })}
                                </div>
                            ))}
                        </div>
                    </div>
                    <div className={styles.times} aria-hidden="true">
                        <time>{formatTime.format(new Date(points[0].from))}</time>
                        <time>{formatTime.format(new Date(points[points.length - 1].from))}</time>
                    </div>
                    <details className={styles.chartData}>
                        <summary>Ver dados do gráfico</summary>
                        <DataTable caption={`Amostras de ${title.toLowerCase()}`}>
                                <thead><tr><th scope="col">Início</th>{series.map(item =>
                                    <th scope="col" key={item.field}>{item.label}</th>)}</tr></thead>
                                <tbody>{points.map(point => (
                                    <tr key={point.from}>
                                        <th scope="row">{formatDate.format(new Date(point.from))}</th>
                                        {series.map(item => <td key={item.field}>{measure(point[item.field] ?? null, unit)}</td>)}
                                    </tr>
                                ))}</tbody>
                        </DataTable>
                    </details>
                </>
            )}
        </section>
    );
}

const sortOptions = {
    requests: "Volume",
    p95Ms: "Latência p95",
    serverErrors: "Falhas 5xx",
    clientErrors: "Erros 4xx",
} as const;

function Endpoints({ endpoints }: { endpoints: EndpointHealth[] }) {
    const [params, setParams] = useSearchParams();
    const { state } = useLocation();
    const sort = Object.keys(sortOptions).find(key => key === params.get("ordenar")) as keyof typeof sortOptions | undefined;
    const search = params.get("rota") ?? "";
    const key = sort ?? "requests";
    const sorted = endpoints.filter(endpoint =>
        `${endpoint.method} ${endpoint.route}`.toLowerCase().includes(search.trim().toLowerCase()))
        .sort((a, b) => (b.summary[key] ?? -1) - (a.summary[key] ?? -1));
    function update(name: string, value: string) {
        setParams(previous => {
            const next = new URLSearchParams(previous);
            if (value) next.set(name, value);
            else next.delete(name);
            return next;
        }, { replace: true, state });
    }

    return (
        <section className={styles.panel}>
            <div className={styles.sectionHeader}>
                <h2>Endpoints</h2>
            </div>
            {endpoints.length > 0 && <div className={adminStyles.toolbar}>
                <Field label="Buscar método ou rota">{props => <Input {...props} type="search" value={search}
                    onChange={event => update("rota", event.target.value)} />}</Field>
                <Field label="Ordenar por">{props => <Select {...props} value={key} onChange={event => update("ordenar", event.target.value)}>
                    {Object.entries(sortOptions).map(([value, label]) => <option key={value} value={value}>{label}</option>)}
                </Select>}</Field>
            </div>}
            {sorted.length === 0 ? <EmptyState title="Nenhum endpoint encontrado"
                description={endpoints.length ? "Experimente outro método ou rota." : "Ainda não há tráfego no período selecionado."} /> : (
                <>
                    <p className={styles.muted}>O p95 é estimado. Endpoints com p95 a partir de 1 s são destacados.</p>
                    <DataTable caption="Métricas por endpoint">
                            <thead>
                                <tr>
                                    <th scope="col">Método e rota</th><th scope="col">Volume</th>
                                    <th scope="col">Média</th><th scope="col">p95</th>
                                    <th scope="col">4xx</th><th scope="col">5xx</th><th scope="col">Status HTTP</th>
                                </tr>
                            </thead>
                            <tbody>{sorted.map(({ method, route, summary, statusCodes }) => (
                                <tr key={`${method} ${route}`}>
                                    <th scope="row"><strong>{method}</strong><code>{route}</code></th>
                                    <td>{formatNumber.format(summary.requests)}</td>
                                    <td>{measure(summary.averageMs, " ms")}</td>
                                    <td className={(summary.p95Ms ?? 0) >= 1000 ? styles.client : undefined}>
                                        {measure(summary.p95Ms, " ms")}
                                        {(summary.p95Ms ?? 0) >= 1000 && <div><Badge tone="warning">Lento</Badge></div>}
                                    </td>
                                    <td className={summary.clientErrors > 0 ? styles.client : undefined}>
                                        {formatNumber.format(summary.clientErrors)}
                                        <span className={styles.cellDetail}>{measure(summary.clientErrorRate, "%")}</span>
                                    </td>
                                    <td className={summary.serverErrors > 0 ? styles.server : undefined}>
                                        {formatNumber.format(summary.serverErrors)}
                                        <span className={styles.cellDetail}>{measure(summary.serverErrorRate, "%")}</span>
                                    </td>
                                    <td>{Object.entries(statusCodes).map(([status, count]) => (
                                        <span key={status} className={styles.statusCode}>
                                            {status === "0" ? "Outros" : status} · {formatNumber.format(count)}
                                        </span>
                                    ))}</td>
                                </tr>
                            ))}</tbody>
                    </DataTable>
                </>
            )}
        </section>
    );
}

function HealthSummary({ data, hours, stale }: { data: ApiHealthSnapshot; hours: HealthWindow; stale: boolean }) {
    const { process, traffic } = data;
    const points = chartPoints(data.history, hours);
    return (
        <>
            <h2>Processo e dependências</h2>
            <dl className={styles.cards}>
                <div><dt>API</dt><dd><Badge tone={stale ? "warning" : "success"}>{stale ? "Última amostra" : "Disponível"}</Badge></dd><small>Ativa há {uptime(data.uptimeSeconds)}</small></div>
                <div><dt>MySQL</dt><dd><Badge tone={process.mySqlAvailable === false ? "danger" : process.mySqlAvailable ? "success" : "neutral"}>{
                    process.mySqlAvailable === null ? "Aguardando" : process.mySqlAvailable ? "Conectado" : "Indisponível"
                }</Badge></dd><small>{process.sampledAt ? `Sondagem às ${formatTime.format(new Date(process.sampledAt))}` : "Sondagem inicial"}</small></div>
                <div><dt>CPU do processo</dt><dd>{measure(process.cpuPercent, "%")}</dd><small>Média {measure(process.averageCpuPercent, "%")}</small></div>
                <div><dt>RAM do processo</dt><dd>{measure(process.memoryMiB, " MiB")}</dd><small>Média {measure(process.averageMemoryMiB, " MiB")}</small></div>
            </dl>
            <h2>Tráfego no período</h2>
            <dl className={styles.cards}>
                <div><dt>Requisições</dt><dd>{formatNumber.format(traffic.requests)}</dd></div>
                <div><dt>Latência p95</dt><dd>{measure(traffic.p95Ms, " ms")}</dd><small>Média {measure(traffic.averageMs, " ms")}</small></div>
                <div><dt>Erros 4xx</dt><dd>{formatNumber.format(traffic.clientErrors)}</dd><small>{measure(traffic.clientErrorRate, "%")} das requisições</small></div>
                <div><dt>Falhas 5xx</dt><dd>{formatNumber.format(traffic.serverErrors)}</dd><small>{measure(traffic.serverErrorRate, "%")} das requisições</small></div>
            </dl>
            <p className={styles.muted}>
                Dados de {formatDate.format(new Date(data.from))} até {formatDate.format(new Date(data.to))} ·
                Intervalos de {hours === 1 ? "5 min" : "até 1 h"} nos gráficos.
            </p>
            <div className={styles.charts}>
                <TrafficChart points={points} />
                <TrafficChart points={points} errors />
            </div>
            <div className={styles.charts}>
                <MetricChart points={data.history} title="CPU ao longo do tempo" unit="%"
                    series={[{ label: "CPU média", field: "averageCpuPercent" }]} />
                <MetricChart points={data.history} title="RAM ao longo do tempo" unit=" MiB"
                    series={[{ label: "RAM média", field: "averageMemoryMiB" }]} />
                <MetricChart points={data.history} title="Latência ao longo do tempo" unit=" ms"
                    series={[{ label: "Média", field: "averageMs" }, { label: "p95 estimado", field: "p95Ms" }]} />
            </div>
            <Endpoints endpoints={data.endpoints} />
        </>
    );
}

function HealthWindowContent({ hours }: { hours: HealthWindow }) {
    const [attempt, setAttempt] = useState(0);
    const result = useHealthSnapshot(hours, attempt);
    if (!result) return <p role="status">Carregando métricas da API…</p>;
    return <>
        {result.error && <Callout tone="danger" role="alert" title={result.error}>
            {result.data && <p>O painel exibe a última amostra disponível para este período.</p>}
            <Button onClick={() => setAttempt(value => value + 1)}>Tentar novamente</Button>
        </Callout>}
        {result.data && <HealthSummary data={result.data} hours={hours} stale={Boolean(result.error)} />}
    </>;
}

export function ApiHealth() {
    const { hasRole } = useAuth();
    const { theme } = useTheme();
    const { state } = useLocation();
    const [params, setParams] = useSearchParams();
    const hours: HealthWindow = params.get("horas") === "24" ? 24 : 1;
    if (!hasRole("Admin")) return <Navigate to="/" replace />;

    return (
        <div className={adminStyles.page} data-rw-theme={theme}>
            <header className={`${adminStyles.header} ${styles.header}`}>
                <div>
                    <ButtonLink variant="ghost" to={adminBack(state)}>Voltar à administração</ButtonLink>
                    <h1>Saúde da API</h1>
                    <p>Atualização a cada 30 s. O histórico em memória é perdido ao reiniciar a API.</p>
                </div>
                <Field label="Período">{props => <Select {...props} value={hours} onChange={event => {
                    const value = event.currentTarget.value;
                    // Keep the visible selection aligned with the rendered snapshot until routing commits.
                    event.currentTarget.value = String(hours);
                    setParams(previous => {
                        const next = new URLSearchParams(previous);
                        if (value === "24") next.set("horas", "24");
                        else next.delete("horas");
                        return next;
                    }, { state });
                }}>
                    <option value={1}>Última hora</option>
                    <option value={24}>Últimas 24 horas</option>
                </Select>}</Field>
            </header>
            <HealthWindowContent key={hours} hours={hours} />
        </div>
    );
}
