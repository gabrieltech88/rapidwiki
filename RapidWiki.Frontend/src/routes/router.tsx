import { createBrowserRouter } from "react-router";

import { AppLayout } from "@/components/AppLayout/AppLayout";
import { LoadingScreen } from "@/components/LoadingScreen/LoadingScreen";
import { ProtectedRoute } from "@/components/ProtectedRoute/ProtectedRoute";

import { ChangePassword } from "@/pages/ChangePassword/ChangePassword";
import { Home } from "@/pages/Home/Home";
import { Login } from "@/pages/Login/Login";
import { NotFound } from "@/pages/NotFound/NotFound";
import { ForgotPassword, ResetPassword } from "@/pages/PasswordRecovery/PasswordRecovery";

export const router = createBrowserRouter([
    {
        path: "/login",
        element: <Login />,
    },

    { path: "/forgot-password", element: <ForgotPassword /> },
    { path: "/reset-password", element: <ResetPassword /> },

    {
        path: "/change-password",
        element: <ChangePassword />,
    },

    {
        element: <ProtectedRoute />,
        HydrateFallback: LoadingScreen,

        children: [
            {
                path: "/",
                element: <AppLayout />,

                children: [
                    {
                        index: true,
                        element: <Home />,
                    },

                    {
                        path: "admin",
                        lazy: async () => ({ Component: (await import("@/pages/Admin/Admin")).Admin }),
                    },

                    {
                        path: "admin/saude-api",
                        lazy: async () => ({ Component: (await import("@/pages/Admin/ApiHealth")).ApiHealth }),
                    },

                    {
                        path: "admin/gmud",
                        lazy: async () => ({ Component: (await import("@/pages/Admin/GmudCatalogAdmin")).GmudCatalogAdmin }),
                    },

                    { path: "notifications", lazy: async () => ({ Component: (await import("@/pages/Notifications/Notifications")).Notifications }) },
                    { path: "avisos", lazy: async () => ({ Component: (await import("@/pages/Avisos/Avisos")).Avisos }) },
                    { path: "avisos/novo", lazy: async () => ({ Component: (await import("@/pages/Avisos/AvisoForm")).AvisoForm }) },
                    { path: "avisos/:id", lazy: async () => ({ Component: (await import("@/pages/Avisos/Avisos")).Aviso }) },
                    { path: "avisos/:id/indicadores", lazy: async () => ({ Component: (await import("@/pages/Avisos/AvisoIndicadores")).AvisoIndicadores }) },
                    { path: "avisos/:id/editar", lazy: async () => ({ Component: (await import("@/pages/Avisos/AvisoForm")).AvisoForm }) },

                    {
                        path: "drafts",
                        lazy: async () => ({ Component: (await import("@/pages/Drafts/Drafts")).Drafts }),
                    },

                    {
                        path: "procedures/drafts",
                        lazy: async () => ({ Component: (await import("@/pages/Drafts/Drafts")).Drafts }),
                    },

                    {
                        path: "departments",
                        lazy: async () => ({ Component: (await import("@/pages/Departments/Departments")).Departments }),
                    },

                    {
                        path: "departments/:departmentId",
                        lazy: async () => ({ Component: (await import("@/pages/Department/Department")).Department }),
                    },

                    {
                        path: "departments/:departmentId/procedures",
                        lazy: async () => ({ Component: (await import("@/pages/Department/Department")).Department }),
                    },

                    { path: "departments/:departmentId/mind-maps", lazy: async () => ({ Component: (await import("@/pages/MindMaps/MindMapCatalog")).MindMapCatalog }) },
                    { path: "drafts/mind-maps", lazy: async () => ({ Component: (await import("@/pages/MindMaps/MindMapCatalog")).DraftMindMapCatalog }) },
                    { path: "mind-maps/new", lazy: async () => ({ Component: (await import("@/pages/MindMaps/MindMapCreate")).MindMapCreate }) },
                    {
                        path: "mind-maps/:mindMapId",
                        lazy: async () => ({ Component: (await import("@/pages/MindMaps/MindMapView")).MindMapView }),
                    },
                    {
                        path: "mind-maps/:mindMapId/edit",
                        lazy: async () => ({ Component: (await import("@/pages/MindMaps/MindMapEditor")).MindMapEditor }),
                    },

                    {
                        path: "departments/:departmentId/arquivos",
                        lazy: async () => ({ Component: (await import("@/pages/Arquivos/Arquivos")).Arquivos }),
                    },

                    {
                        path: "arquivos/novo",
                        lazy: async () => ({ Component: (await import("@/pages/ArquivoForm/ArquivoForm")).ArquivoForm }),
                    },

                    {
                        path: "procedures/new",
                        lazy: async () => ({ Component: (await import("@/pages/ProcedureForm/ProcedureForm")).ProcedureForm }),
                    },

                    {
                        path: "documentation-standard",
                        lazy: async () => ({ Component: (await import("@/pages/DocumentationStandard/DocumentationStandard")).DocumentationStandard }),
                    },

                    {
                        path: "procedures/:procedureId",
                        lazy: async () => ({ Component: (await import("@/pages/Procedure/Procedure")).Procedure }),
                    },

                    {
                        path: "procedures/:procedureId/edit",
                        lazy: async () => ({ Component: (await import("@/pages/ProcedureForm/ProcedureForm")).ProcedureForm }),
                    },

                    {
                        path: "gmuds",
                        lazy: async () => ({ Component: (await import("@/pages/Gmud/GmudList")).GmudList }),
                    },

                    {
                        path: "gmuds/nova",
                        lazy: async () => ({ Component: (await import("@/pages/Gmud/GmudForm")).GmudForm }),
                    },

                    {
                        path: "gmuds/:gmudId",
                        lazy: async () => ({ Component: (await import("@/pages/Gmud/GmudDetail")).GmudDetail }),
                    },

                    {
                        path: "gmuds/:gmudId/editar",
                        lazy: async () => ({ Component: (await import("@/pages/Gmud/GmudForm")).GmudForm }),
                    },
                ],
            },
        ],
    },
    { path: "*", element: <NotFound /> },
]);
