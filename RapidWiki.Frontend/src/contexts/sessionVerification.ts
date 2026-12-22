import { isAxiosError } from "axios";
import type { User } from "../types/User";

export type SessionVerification =
    | { status: "authenticated"; user: User }
    | { status: "not-established" }
    | { status: "unavailable" };

export async function readSession(getUser: () => Promise<User>): Promise<SessionVerification> {
    try {
        return { status: "authenticated", user: await getUser() };
    } catch (error) {
        return { status: isAxiosError(error) && error.response?.status === 401 ? "not-established" : "unavailable" };
    }
}
