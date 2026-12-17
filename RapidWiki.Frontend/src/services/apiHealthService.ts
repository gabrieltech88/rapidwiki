import { api } from "@/api/api";
import type { ApiHealthSnapshot, HealthWindow } from "@/types/ApiHealth";

export async function getApiHealth(hours: HealthWindow, signal: AbortSignal): Promise<ApiHealthSnapshot> {
    const { data } = await api.get<ApiHealthSnapshot>("/administracao/saude-api", {
        params: { hours },
        signal,
        timeout: 8000,
    });

    if (!data?.process || !data.traffic || !Array.isArray(data.endpoints) || !Array.isArray(data.history)) {
        throw new Error("Resposta inválida do painel de saúde.");
    }

    return data;
}
