import * as DropdownMenu from "@radix-ui/react-dropdown-menu";
import clsx from "clsx";
import {
    Building2, ChevronDown, ClipboardList, Files, FileText, Home, Megaphone, Network,
    PanelLeftClose, PanelLeftOpen, Plus, Settings, Star, X, type LucideIcon,
} from "lucide-react";
import { useState, type MouseEvent } from "react";
import { Link, useMatch, useSearchParams } from "react-router";

import { Button } from "@/design-system/Controls";
import { useTheme } from "@/contexts/ThemeContext";
import { useAuth } from "@/hooks/useAuth";
import { useDepartmentFavorites } from "@/hooks/useDepartmentFavorites";
import { permissoesAviso } from "@/types/Aviso";
import styles from "./Sidebar.module.css";

interface SidebarProps {
    collapsed?: boolean;
    onToggleCollapsed?: () => void;
    onClose?: () => void;
    menuContainer?: HTMLElement | null;
}

interface Destination {
    to: string;
    label: string;
    icon: LucideIcon;
    current?: boolean;
    within?: boolean;
}

function NavigationLink({ to, label, icon: Icon, current, within, onClose }: Destination & { onClose?: () => void }) {
    const exact = useMatch({ path: to, end: true });
    const isCurrent = current || Boolean(exact);

    function closeOnNavigation(event: MouseEvent<HTMLAnchorElement>) {
        if (event.button === 0 && !event.metaKey && !event.ctrlKey && !event.shiftKey && !event.altKey) onClose?.();
    }

    return (
        <Link to={to} title={label} aria-current={isCurrent ? "page" : undefined}
            data-active={isCurrent || within || undefined} className={styles.navItem} onClick={closeOnNavigation}>
            <Icon size={18} aria-hidden="true" />
            <span className={styles.itemLabel}>{label}</span>
        </Link>
    );
}

export function Sidebar({ collapsed = false, onToggleCollapsed, onClose, menuContainer }: SidebarProps) {
    const { theme } = useTheme();
    const { can, hasRole } = useAuth();
    const { favorites, reloadFavorites } = useDepartmentFavorites();
    const [favoritesOpen, setFavoritesOpen] = useState(true);
    const [selection, setSelection] = useState<{ routeId?: string; departmentId?: string }>();
    const activeDepartmentId = useMatch("/departments/:departmentId/*")?.params.departmentId;
    const legacyDepartment = useMatch("/departments/:departmentId")?.params.departmentId;
    const departmentSection = useMatch("/departments/:departmentId/:section")?.params.section;
    const gmudRoute = useMatch("/gmuds/*");
    const newsRoute = useMatch("/avisos/*");
    const adminRoute = useMatch("/admin/*");
    const draftsRoute = useMatch("/drafts/*");
    const legacyDrafts = useMatch("/procedures/drafts");
    const mapRoute = useMatch("/mind-maps/:mapId/*");
    const [search] = useSearchParams();
    const department = activeDepartmentId ?? (mapRoute ? search.get("department") : null);

    const canEdit = hasRole("Admin") || hasRole("Editor");
    const canProcedureDrafts = canEdit && can("procedimentos.listar-rascunhos");
    const canMapDrafts = canEdit && can("mapas-mentais.consultar-edicao");
    const canListDepartments = can("departamentos.listar");
    const mapDraftOrigin = Boolean(mapRoute && search.get("from") === "drafts");
    const favoriteContext = activeDepartmentId ?? (mapDraftOrigin ? undefined : department ?? undefined);
    const expandedDepartment = selection?.routeId === favoriteContext && selection ? selection.departmentId : favoriteContext;
    const visibleFavorites = !collapsed && favoritesOpen;
    const departmentLinks = [
        { allowed: can("procedimentos.listar"), segment: "procedures", label: "Procedimentos", icon: FileText },
        { allowed: can("mapas-mentais.listar"), segment: "mind-maps", label: "Mapas mentais", icon: Network },
        { allowed: can("arquivos.listar"), segment: "arquivos", label: "Arquivos", icon: Files },
    ].filter(item => item.allowed);
    const canSeeFavorites = canListDepartments && can("departamentos.listar-favoritos") && departmentLinks.length > 0;

    const createSearch = department ? "?" + new URLSearchParams({ department }) : "";
    const uploadSearch = department ? "?" + new URLSearchParams({ departmentId: department }) : "";
    const createItems = [
        { allowed: canEdit && can("procedimentos.criar"), to: "/procedures/new" + createSearch, label: "Novo procedimento", icon: FileText },
        { allowed: canEdit && can("mapas-mentais.criar"), to: "/mind-maps/new" + createSearch, label: "Novo mapa mental", icon: Network },
        { allowed: hasRole("Admin") && can("arquivos.enviar"), to: "/arquivos/novo" + uploadSearch, label: "Enviar arquivo", icon: Files },
        { allowed: canEdit && can("gmuds.criar"), to: "/gmuds/nova", label: "Nova GMUD", icon: ClipboardList },
        { allowed: canEdit && can(permissoesAviso.consultar) && can(permissoesAviso.criar), to: "/avisos/novo", label: "Novo aviso", icon: Megaphone },
    ].filter(item => item.allowed);

    const modules = [
        { allowed: true, to: "/", label: "Início", icon: Home },
        { allowed: canListDepartments, to: "/departments", label: "Departamentos", icon: Building2, within: Boolean(activeDepartmentId || (mapRoute && !mapDraftOrigin && department)) },
        { allowed: can(permissoesAviso.consultar), to: "/avisos", label: "Mural de avisos", icon: Megaphone, within: Boolean(newsRoute) },
        { allowed: can("gmuds.listar"), to: "/gmuds", label: "GMUDs", icon: ClipboardList, within: Boolean(gmudRoute) },
        {
            allowed: canProcedureDrafts || canMapDrafts, to: canProcedureDrafts ? "/drafts" : "/drafts/mind-maps",
            label: "Rascunhos", icon: FileText, within: Boolean(draftsRoute || legacyDrafts || mapDraftOrigin), current: Boolean(legacyDrafts),
        },
    ];
    const collapseLabel = collapsed ? "Expandir barra lateral" : "Recolher barra lateral";

    return (
        <aside data-rw-theme={theme} className={clsx(styles.sidebar, collapsed && styles.collapsed, onClose && styles.mobile)}>
            <div className={styles.brandRow}>
                <div className={styles.brand}>
                    <img src="/favicon.png" alt="" width={26} height={26} />
                    <span>RapidWiki</span>
                </div>
                {onClose ? (
                    <Button variant="ghost" iconOnly aria-label="Fechar menu" onClick={onClose}>
                        <X size={19} aria-hidden="true" />
                    </Button>
                ) : (
                    <Button variant="ghost" iconOnly aria-label={collapseLabel} title={collapseLabel}
                        aria-expanded={!collapsed} aria-controls="sidebar-navigation" onClick={onToggleCollapsed}>
                        {collapsed ? <PanelLeftOpen size={18} aria-hidden="true" /> : <PanelLeftClose size={18} aria-hidden="true" />}
                    </Button>
                )}
            </div>
            <nav className={styles.navigation} id="sidebar-navigation" aria-label="Navegação principal">
                {createItems.length > 0 && (
                    <DropdownMenu.Root modal={false}>
                        <DropdownMenu.Trigger asChild>
                            <Button variant="primary" className={styles.create} iconOnly={collapsed} aria-label="Criar" title={collapsed ? "Criar" : undefined}>
                                <Plus size={18} aria-hidden="true" />
                                <span className={styles.itemLabel}>Criar</span>
                                {!collapsed && <ChevronDown size={15} aria-hidden="true" />}
                            </Button>
                        </DropdownMenu.Trigger>
                        <DropdownMenu.Portal container={menuContainer ?? undefined}>
                            <DropdownMenu.Content data-rw-theme={theme} className={styles.createMenu}
                                side={collapsed ? "right" : "bottom"} align="start" sideOffset={6} collisionPadding={12}>
                                {createItems.map(({ to, label, icon: Icon }) => (
                                    <DropdownMenu.Item key={to} className={styles.menuItem} asChild onSelect={onClose}>
                                        <Link to={to}><Icon size={17} aria-hidden="true" />{label}</Link>
                                    </DropdownMenu.Item>
                                ))}
                            </DropdownMenu.Content>
                        </DropdownMenu.Portal>
                    </DropdownMenu.Root>
                )}
                <div className={styles.section} role="group" aria-label="Módulos">
                    <h2 className={styles.sectionTitle}>Módulos</h2>
                    {modules.filter(item => item.allowed).map(item => (
                        <NavigationLink key={item.to} {...item} onClose={onClose} />
                    ))}
                </div>
                {canSeeFavorites && (
                    <div className={styles.section} role="group" aria-label="Departamentos favoritos">
                        <button className={styles.favoriteToggle} type="button" title={collapsed ? "Favoritos" : undefined}
                            aria-expanded={visibleFavorites} aria-controls="sidebar-favorites"
                            onClick={() => {
                                setFavoritesOpen(collapsed || !favoritesOpen);
                                if (collapsed) onToggleCollapsed?.();
                            }}>
                            {collapsed && <Star size={18} aria-hidden="true" />}
                            <span className={styles.itemLabel}>Favoritos</span>
                            {!collapsed && <ChevronDown className={styles.disclosure} size={15} aria-hidden="true" />}
                        </button>
                        <div id="sidebar-favorites" hidden={!visibleFavorites}>
                            {favorites.status === "loading" && <p className={styles.hint} role="status">Carregando favoritos…</p>}
                            {favorites.status === "error" && (
                                <div className={styles.favoriteError}>
                                    <p className={styles.hint} role="alert">Favoritos indisponíveis.</p>
                                    <Button variant="ghost" onClick={reloadFavorites}>Tentar novamente</Button>
                                </div>
                            )}
                            {favorites.status === "ready" && favorites.departments.length === 0 && (
                                <p className={styles.hint}>Nenhum departamento favorito.</p>
                            )}
                            {favorites.status === "ready" && favorites.departments.map(({ id, name }) => {
                                const expanded = expandedDepartment === id;
                                return (
                                    <div key={id}>
                                        <button type="button" className={styles.navItem} title={name} aria-expanded={expanded}
                                            aria-controls={"favorite-" + id}
                                            onClick={() => setSelection({ routeId: favoriteContext, departmentId: expanded ? undefined : id })}>
                                            <span className={styles.itemLabel}>{name}</span>
                                            <ChevronDown className={styles.disclosure} size={15} aria-hidden="true" />
                                        </button>
                                        <div className={styles.departmentLinks} id={"favorite-" + id} hidden={!expanded}>
                                            {departmentLinks.map(({ segment, label, icon }) => (
                                                <NavigationLink key={segment} to={"/departments/" + encodeURIComponent(id) + "/" + segment}
                                                    label={label} icon={icon} onClose={onClose}
                                                    current={segment === "procedures" && legacyDepartment === id}
                                                    within={favoriteContext === id && (departmentSection === segment || (Boolean(mapRoute) && segment === "mind-maps"))} />
                                            ))}
                                        </div>
                                    </div>
                                );
                            })}
                        </div>
                    </div>
                )}
                {can("administracao.listar-usuarios") && (
                    <div className={styles.section} role="group" aria-label="Gerenciamento">
                        <h2 className={styles.sectionTitle}>Gerenciamento</h2>
                        <NavigationLink to="/admin" label="Administração" icon={Settings} within={Boolean(adminRoute)} onClose={onClose} />
                    </div>
                )}
            </nav>
        </aside>
    );
}
