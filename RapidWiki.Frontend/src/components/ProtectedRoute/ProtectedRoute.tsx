import {
    Navigate,
    Outlet,
    useLocation,
} from "react-router";

import { LoadingScreen } from "@/components/LoadingScreen/LoadingScreen";

import { useAuth } from "@/hooks/useAuth";
import { gmudLoginDestination } from "@/routes/gmudLoginDestination";

export function ProtectedRoute() {
    const { pathname } = useLocation();
    const {
        user,
        isAuthenticated,
        isLoading,
    } = useAuth();

    if (isLoading) {
        return <LoadingScreen />;
    }

    if (!isAuthenticated) {
        return (
            <Navigate
                to="/login"
                replace
                state={{ gmudDestination: gmudLoginDestination(pathname) }}
            />
        );
    }

    if (user?.mustChangePassword) {
        return (
            <Navigate
                to="/change-password"
                replace
            />
        );
    }

    return <Outlet />;
}
