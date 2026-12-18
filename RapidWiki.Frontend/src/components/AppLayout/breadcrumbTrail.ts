import { matchPath } from "react-router";

export interface Breadcrumb {
    label: string;
    to?: string;
}

interface BreadcrumbContext {
    pathname: string;
    search: string;
    can: (permission: string) => boolean;
    departmentName: (id: string) => string | undefined;
}

const home: Breadcrumb = { label: "Início", to: "/" };

function parent(label: string, to: string, allowed: boolean): Breadcrumb {
    return { label, to: allowed ? to : undefined };
}

export function breadcrumbTrail({ pathname, search, can, departmentName }: BreadcrumbContext): Breadcrumb[] {
    const path = pathname.replace(/\/+$/, "").toLowerCase() || "/";
    const params = new URLSearchParams(search);
    const departments = parent("Departamentos", "/departments", can("departamentos.listar"));
    const departmentRoute = matchPath("/departments/:departmentId/*", pathname);
    const departmentId = departmentRoute?.params.departmentId;
    if (departmentId) {
        const root = "/departments/" + encodeURIComponent(departmentId);
        const section = departmentRoute.params["*"];
        const name = departmentName(departmentId) ?? "Departamento";
        const labels: Record<string, string> = { "mind-maps": "Mapas mentais", arquivos: "Arquivos" };
        const label = section ? (labels[section.toLowerCase()] ?? "Procedimentos") : "Procedimentos";
        return [
            home, departments,
            parent(name, root + "/procedures", label !== "Procedimentos" && can("departamentos.listar") && can("procedimentos.listar")),
            { label },
        ];
    }

    const gmuds = parent("GMUDs", "/gmuds", can("gmuds.listar"));
    const mural = parent("Mural de avisos", "/avisos", can("comunicacao.consultar-avisos"));
    const admin = parent("Administração", "/admin", can("administracao.listar-usuarios"));
    const fixed: Record<string, Breadcrumb[]> = {
        "/": [],
        "/departments": [departments],
        "/admin": [admin],
        "/admin/saude-api": [admin, { label: "Saúde da API" }],
        "/admin/gmud": [admin, { label: "Catálogos de GMUD" }],
        "/notifications": [{ label: "Notificações" }],
        "/avisos": [mural],
        "/avisos/novo": [mural, { label: "Novo aviso" }],
        "/drafts": [{ label: "Rascunhos" }],
        "/procedures/drafts": [{ label: "Rascunhos" }, { label: "Procedimentos" }],
        "/drafts/mind-maps": [{ label: "Rascunhos" }, { label: "Mapas mentais" }],
        "/gmuds": [gmuds],
        "/gmuds/nova": [gmuds, { label: params.has("origem") ? "GMUD de correção" : "Nova GMUD" }],
        "/arquivos/novo": [{ label: "Enviar arquivo" }],
        "/procedures/new": [{ label: "Novo procedimento" }],
        "/documentation-standard": [{ label: "Padrão de documentação" }],
    };
    if (fixed[path]) return [home, ...fixed[path]];

    const detailRoutes: {
        pattern: string;
        category?: Breadcrumb;
        label: string;
        permission: string;
        actions: Readonly<Record<string, string | undefined>>;
    }[] = [
        { pattern: "/gmuds/:id", category: gmuds, label: "Detalhe da GMUD", permission: "gmuds.consultar", actions: { editar: "Editar GMUD" } },
        { pattern: "/avisos/:id", category: mural, label: "Comunicado", permission: "comunicacao.consultar-avisos", actions: { editar: "Editar aviso", indicadores: "Indicadores" } },
        { pattern: "/procedures/:id", label: "Procedimento", permission: "procedimentos.consultar", actions: { edit: "Editar procedimento" } },
        { pattern: "/mind-maps/:id", label: "Mapa mental", permission: "mapas-mentais.consultar", actions: { edit: "Editar mapa mental" } },
    ];

    if (path === "/mind-maps/new") return [home, { label: "Novo mapa mental" }];

    for (const { pattern, category, label, permission, actions } of detailRoutes) {
        const match = matchPath(pattern + "/*", pathname);
        const id = match?.params.id;
        if (!id) continue;

        const crumbs = category ? [home, category] : [home];
        if (pattern === "/mind-maps/:id") {
            const origin = params.get("department");
            if (origin && /^[a-f\d-]{36}$/i.test(origin)) {
                const catalog = "/departments/" + encodeURIComponent(origin) + "/mind-maps";
                const drafts = params.get("from") === "drafts";
                crumbs.push(departments, parent(departmentName(origin) ?? "Mapas mentais",
                    drafts ? catalog + "?status=rascunhos" : catalog,
                    can("departamentos.listar") && (drafts ? can("mapas-mentais.consultar-edicao") : can("mapas-mentais.listar"))));
            } else if (params.get("from") === "drafts") {
                crumbs.push(parent("Rascunhos de mapas", "/drafts/mind-maps", can("mapas-mentais.consultar-edicao")));
            }
        }
        const action = match.params["*"]?.toLowerCase();
        const actionLabel = action ? actions[action] : undefined;
        if (!actionLabel) return [...crumbs, { label }];
        const detail = pattern.replace(":id", encodeURIComponent(id));
        return [...crumbs, parent(label, detail + search, can(permission)), { label: actionLabel }];
    }
    return [home];
}
