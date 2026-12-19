import type { HealthWindow } from "../../types/ApiHealth";

export function healthForPeriod<T extends { hours: HealthWindow }>(result: T | undefined, hours: HealthWindow): T | undefined {
    return result?.hours === hours ? result : undefined;
}
