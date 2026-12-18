import { createBrowserRouter } from "react-router";

import { AppLayout } from "@/components/AppLayout/AppLayout";
import { LoadingScreen } from "@/components/LoadingScreen/LoadingScreen";
import { ProtectedRoute } from "@/components/ProtectedRoute/ProtectedRoute";

import { Admin } from "@/pages/Admin/Admin";
import { ArquivoForm } from "@/pages/ArquivoForm/ArquivoForm";
import { Arquivos } from "@/pages/Arquivos/Arquivos";
import { ChangePassword } from "@/pages/ChangePassword/ChangePassword";
import { Department } from "@/pages/Department/Department";
import { Departments } from "@/pages/Departments/Departments";
import { DocumentationStandard } from "@/pages/DocumentationStandard/DocumentationStandard";
import { Drafts } from "@/pages/Drafts/Drafts";
import { GmudDetail } from "@/pages/Gmud/GmudDetail";
import { GmudForm } from "@/pages/Gmud/GmudForm";
import { GmudList } from "@/pages/Gmud/GmudList";
import { Home } from "@/pages/Home/Home";
import { Login } from "@/pages/Login/Login";
import { MindMapCatalog } from "@/pages/MindMaps/MindMapCatalog";
import { Notifications } from "@/pages/Notifications/Notifications";
import { NotFound } from "@/pages/NotFound/NotFound";
import { MindMapCreate } from "@/pages/MindMaps/MindMapCreate";
import { ForgotPassword, ResetPassword } from "@/pages/PasswordRecovery/PasswordRecovery";
import { Procedure } from "@/pages/Procedure/Procedure";
import { ProcedureForm } from "@/pages/ProcedureForm/ProcedureForm";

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
                        element: <Admin />,
                    },

                    {
                        path: "admin/saude-api",
                        lazy: async () => ({ Component: (await import("@/pages/Admin/ApiHealth")).ApiHealth }),
                    },

                    {
                        path: "admin/gmud",
                        lazy: async () => ({ Component: (await import("@/pages/Admin/GmudCatalogAdmin")).GmudCatalogAdmin }),
                    },

                    { path: "notifications", element: <Notifications /> },
                    { path: "avisos", lazy: async () => ({ Component: (await import("@/pages/Avisos/Avisos")).Avisos }) },
                    { path: "avisos/novo", lazy: async () => ({ Component: (await import("@/pages/Avisos/AvisoForm")).AvisoForm }) },
                    { path: "avisos/:id", lazy: async () => ({ Component: (await import("@/pages/Avisos/Avisos")).Aviso }) },
                    { path: "avisos/:id/indicadores", lazy: async () => ({ Component: (await import("@/pages/Avisos/AvisoIndicadores")).AvisoIndicadores }) },
                    { path: "avisos/:id/editar", lazy: async () => ({ Component: (await import("@/pages/Avisos/AvisoForm")).AvisoForm }) },

                    {
                        path: "drafts",
                        element: <Drafts />,
                    },

                    {
                        path: "procedures/drafts",
                        element: <Drafts />,
                    },

                    {
                        path: "departments",
                        element: <Departments />,
                    },

                    {
                        path: "departments/:departmentId",
                        element: (
                            <Department section="procedures" />
                        ),
                    },

                    {
                        path: "departments/:departmentId/procedures",
                        element: (
                            <Department section="procedures" />
                        ),
                    },

                    { path: "departments/:departmentId/mind-maps", element: <MindMapCatalog /> },
                    { path: "drafts/mind-maps", element: <MindMapCatalog draftsOnly /> },
                    { path: "mind-maps/new", element: <MindMapCreate /> },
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
                        element: <Arquivos />,
                    },

                    {
                        path: "arquivos/novo",
                        element: <ArquivoForm />,
                    },

                    {
                        path: "procedures/new",
                        element: <ProcedureForm />,
                    },

                    {
                        path: "documentation-standard",
                        element: <DocumentationStandard />,
                    },

                    {
                        path: "procedures/:procedureId",
                        element: <Procedure />,
                    },

                    {
                        path: "procedures/:procedureId/edit",
                        element: <ProcedureForm />,
                    },

                    {
                        path: "gmuds",
                        element: <GmudList />,
                    },

                    {
                        path: "gmuds/nova",
                        element: <GmudForm />,
                    },

                    {
                        path: "gmuds/:gmudId",
                        element: <GmudDetail />,
                    },

                    {
                        path: "gmuds/:gmudId/editar",
                        element: <GmudForm />,
                    },
                ],
            },
        ],
    },
    { path: "*", element: <NotFound /> },
]);
