import { Navigate, Outlet, useLocation } from "react-router";
import { SessionUnavailable } from "@/components/AuthScreen/AuthScreen";
import { LoadingScreen } from "@/components/LoadingScreen/LoadingScreen";
import { useAuth } from "@/hooks/useAuth";

export function ProtectedRoute() {
    const { pathname, search, hash } = useLocation();
    const { user, isLoading, sessionUnavailable } = useAuth();
    const state = { destination: pathname + search + hash };

    if (isLoading) return <LoadingScreen />;
    if (sessionUnavailable) return <SessionUnavailable />;
    if (!user) return <Navigate to="/login" replace state={state} />;
    if (user.mustChangePassword) return <Navigate to="/change-password" replace state={state} />;
    return <Outlet />;
}
