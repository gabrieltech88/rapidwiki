import { useToast } from "@/contexts/ToastContext";
import { getOperationError } from "@/api/operationError";
import * as DropdownMenu from "@radix-ui/react-dropdown-menu";
import clsx from "clsx";
import {
    Building2,
    ChevronDown,
    ChevronsUpDown,
    ClipboardList,
    Files,
    FileText,
    Home,
    LogOut,
    Megaphone,
    Moon,
    Network,
    PanelLeftClose,
    PanelLeftOpen,
    Plus,
    PlusSquare,
    Settings,
    Sun,
    UserRound,
    X,
} from "lucide-react";
import { useState, type ReactElement } from "react";
import { Link, NavLink, useMatch, useSearchParams } from "react-router";

import { Tooltip, TooltipContent, TooltipTrigger } from "@/components/tiptap-ui-primitive/tooltip";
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

function SidebarTooltip({ label, enabled, children }: {
    label: string;
    enabled: boolean;
    children: ReactElement;
}) {
    return (
        <Tooltip placement="right" delay={250} open={enabled ? undefined : false}>
            <TooltipTrigger asChild>{children}</TooltipTrigger>
            <TooltipContent>{label}</TooltipContent>
        </Tooltip>
    );
}

function SidebarLink({ to, label, icon, collapsed, onClick, legacyActive }: {
    to: string;
    label: string;
    icon: ReactElement;
    collapsed: boolean;
    onClick?: () => void;
    legacyActive?: boolean;
}) {
    return (
        <SidebarTooltip label={label} enabled={collapsed}>
            <NavLink
                to={to}
                end
                aria-current={legacyActive ? "page" : undefined}
                onClick={onClick}
                className={({ isActive }) => clsx(styles.navItem, (isActive || legacyActive) && styles.active)}
            >
                {icon}
                <span className={styles.itemLabel}>{label}</span>
            </NavLink>
        </SidebarTooltip>
    );
}

function AccountMenu({ collapsed, onClose }: { collapsed: boolean; onClose?: () => void }) {
    const { user, isLoading, logout } = useAuth();
    const notify = useToast();
    const { theme, toggleTheme } = useTheme();

    if (isLoading || !user) {
        return null;
    }

    const name = user.name.trim();
    const initials = name.split(/\s+/).slice(0, 2).map(([initial]) => initial).join("").toUpperCase();
    const accountLabel = name ? `Menu da conta de ${name}` : "Menu da conta";

    async function handleLogout() {
        onClose?.();
        try {
            await logout();
        } catch (error) {
            const message = getOperationError(error, "Não foi possível encerrar a sessão no servidor.");
            if (message) notify({ type: "error", message });
        }
    }

    return (
        <footer className={styles.account}>
            <DropdownMenu.Root>
                <SidebarTooltip label="Menu da conta" enabled={collapsed}>
                    <DropdownMenu.Trigger className={styles.accountTrigger} aria-label={accountLabel}>
                        <span className={styles.avatar} aria-hidden="true">
                            {initials || <UserRound size={16} />}
                        </span>
                        <span className={styles.accountIdentity}>
                            {name && <strong>{name}</strong>}
                            <span>{user.role}</span>
                        </span>
                        <ChevronsUpDown className={styles.accountChevron} size={15} aria-hidden="true" />
                    </DropdownMenu.Trigger>
                </SidebarTooltip>

                <DropdownMenu.Content
                    className={styles.accountMenu}
                    side={collapsed ? "right" : "top"}
                    align={collapsed ? "end" : "start"}
                    sideOffset={8}
                    collisionPadding={8}
                >
                    <DropdownMenu.Label className={styles.menuIdentity}>
                        {name && <strong>{name}</strong>}
                        <span>{user.role}</span>
                    </DropdownMenu.Label>
                    <DropdownMenu.Separator className={styles.menuSeparator} />
                    <DropdownMenu.Item className={styles.menuItem} onSelect={toggleTheme}>
                        {theme === "dark" ? <Sun size={16} aria-hidden="true" /> : <Moon size={16} aria-hidden="true" />}
                        {theme === "dark" ? "Usar tema claro" : "Usar tema escuro"}
                    </DropdownMenu.Item>
                    <DropdownMenu.Item className={styles.menuItem} onSelect={() => void handleLogout()}>
                        <LogOut size={16} aria-hidden="true" /> Sair
                    </DropdownMenu.Item>
                </DropdownMenu.Content>
            </DropdownMenu.Root>
        </footer>
    );
}

export function Sidebar({ collapsed = false, onToggleCollapsed, onClose, menuContainer }: SidebarProps) {
    const { can, hasRole } = useAuth();
    const { favorites, reloadFavorites } = useDepartmentFavorites();
    const [favoritesOpen, setFavoritesOpen] = useState(true);
    const [selection, setSelection] = useState<{ routeId?: string; departmentId?: string }>();
    const activeDepartmentId = useMatch("/departments/:departmentId/*")?.params.departmentId;
    const legacyProcedures = useMatch("/departments/:departmentId");
    const gmudRoute = useMatch("/gmuds/:gmudId/*");
    const viewingGmud = Boolean(gmudRoute && gmudRoute.params.gmudId !== "nova");
    const expandedDepartmentId = selection && selection.routeId === activeDepartmentId
        ? selection.departmentId
        : activeDepartmentId;
    const departments = favorites.status === "ready" ? favorites.departments : [];
    const showFavorites = !collapsed && favoritesOpen;
    const canUpload = hasRole("Admin") && can("arquivos.enviar");
    const canEdit = hasRole("Admin") || hasRole("Editor");
    const canDraft = canEdit && (can("procedimentos.listar-rascunhos") || can("mapas-mentais.consultar-edicao"));
    const mapRoute = useMatch("/mind-maps/:mapId/*");
    const [search] = useSearchParams();
    const department = activeDepartmentId ?? (mapRoute ? search.get("department") : null);
    const createSearch = department ? `?${new URLSearchParams({ department })}` : "";
    const uploadSearch = department ? `?${new URLSearchParams({ departmentId: department })}` : "";
    const createItems = [
        { allowed: canEdit && can("procedimentos.criar"), path: `/procedures/new${createSearch}`, label: "Novo procedimento", Icon: FileText },
        { allowed: canEdit && can("mapas-mentais.criar"), path: `/mind-maps/new${createSearch}`, label: "Novo mapa mental", Icon: Network },
        { allowed: canUpload, path: `/arquivos/novo${uploadSearch}`, label: "Enviar arquivo", Icon: Files },
    ].filter(item => item.allowed);
    const collapseLabel = collapsed ? "Expandir barra lateral" : "Recolher barra lateral";

    function toggleFavorites() {
        if (collapsed) {
            setFavoritesOpen(true);
            onToggleCollapsed?.();
        } else {
            setFavoritesOpen((value) => !value);
        }
    }

    return (
        <aside className={clsx(styles.sidebar, collapsed && styles.collapsed, onClose && styles.mobile)}>
            <header className={styles.header}>
                <div className={styles.brand}>
                    <img src="/favicon.png" alt="" width={24} height={24} />
                    <span>RapidWiki</span>
                </div>

                {onToggleCollapsed && (
                    <SidebarTooltip label={collapseLabel} enabled>
                        <button
                            className={styles.iconButton}
                            type="button"
                            aria-label={collapseLabel}
                            aria-expanded={!collapsed}
                            aria-controls="sidebar-navigation"
                            onClick={onToggleCollapsed}
                        >
                            {collapsed
                                ? <PanelLeftOpen size={18} aria-hidden="true" />
                                : <PanelLeftClose size={18} aria-hidden="true" />}
                        </button>
                    </SidebarTooltip>
                )}

                {onClose && (
                    <button className={styles.iconButton} type="button" aria-label="Fechar menu" onClick={onClose}>
                        <X size={18} aria-hidden="true" />
                    </button>
                )}
            </header>

            <nav className={styles.navigation} id="sidebar-navigation" aria-label="Navegação principal">
                <div className={styles.section} role="group" aria-label="Acesso rápido">
                    <h2 className={styles.sectionTitle}>Acesso rápido</h2>
                    <SidebarLink
                        to="/"
                        label="Início"
                        icon={<Home size={17} aria-hidden="true" />}
                        collapsed={collapsed}
                        onClick={onClose}
                    />
                    <SidebarLink
                        to="/departments"
                        label="Departamentos"
                        icon={<Building2 size={17} aria-hidden="true" />}
                        collapsed={collapsed}
                        onClick={onClose}
                    />
                    {can(permissoesAviso.consultar) && <SidebarLink
                        to="/avisos"
                        label="Mural de avisos"
                        icon={<Megaphone size={17} aria-hidden="true" />}
                        collapsed={collapsed}
                        onClick={onClose}
                    />}
                    {createItems.length > 0 && (
                            <DropdownMenu.Root modal={false}>
                                <DropdownMenu.Trigger className={styles.createTrigger} aria-label="Criar">
                                    <Plus size={17} aria-hidden="true" />
                                    <span className={styles.itemLabel}>Criar</span>
                                    {!collapsed && <ChevronDown size={14} aria-hidden="true" />}
                                </DropdownMenu.Trigger>
                                <DropdownMenu.Portal container={menuContainer}>
                                    <DropdownMenu.Content className={clsx(styles.accountMenu, styles.createMenu)}
                                        side={collapsed ? "right" : "bottom"} align="start" sideOffset={6}>
                                        {createItems.map(({ path, label, Icon }) =>
                                            <DropdownMenu.Item key={label} className={styles.menuItem} asChild onSelect={onClose}>
                                                <Link to={path}><Icon size={16} aria-hidden="true" />{label}</Link>
                                            </DropdownMenu.Item>
                                        )}
                                    </DropdownMenu.Content>
                                </DropdownMenu.Portal>
                            </DropdownMenu.Root>
                    )}
                    {canDraft && (
                            <SidebarLink
                                to="/drafts"
                                label="Rascunhos"
                                icon={<FileText size={17} aria-hidden="true" />}
                                collapsed={collapsed}
                                onClick={onClose}
                            />
                    )}
                </div>

                <div className={styles.section} role="group" aria-label="GMUD">
                    <h2 className={styles.sectionTitle}>GMUD</h2>
                    {canEdit && can("gmuds.criar") && (
                        <SidebarLink
                            to="/gmuds/nova"
                            label="Nova GMUD"
                            icon={<PlusSquare size={17} aria-hidden="true" />}
                            collapsed={collapsed}
                            onClick={onClose}
                        />
                    )}
                    <SidebarLink
                        to="/gmuds"
                        label="GMUDs"
                        icon={<ClipboardList size={17} aria-hidden="true" />}
                        collapsed={collapsed}
                        onClick={onClose}
                        legacyActive={viewingGmud}
                    />
                </div>

                <div className={styles.favorites}>
                    <h2 className={styles.favoritesTitle}>
                        <SidebarTooltip label="Favoritos" enabled={collapsed}>
                            <button
                                className={styles.favoriteToggle}
                                type="button"
                                aria-expanded={showFavorites}
                                aria-controls="sidebar-favorites"
                                onClick={toggleFavorites}
                            >
                                <span className={styles.itemLabel}>Favoritos</span>
                                <ChevronDown className={styles.disclosure} size={14} aria-hidden="true" />
                            </button>
                        </SidebarTooltip>
                    </h2>
                    <div
                        className={clsx(styles.favoritesList, departments.length > 0 && styles.hasFavorites)}
                        id="sidebar-favorites"
                        hidden={!showFavorites}
                    >
                        {favorites.status === "loading" && <p className={styles.hint}>Carregando…</p>}
                        {favorites.status === "error" && (
                            <>
                                <p className={styles.hint}>Favoritos indisponíveis.</p>
                                <button type="button" className={styles.retry} onClick={reloadFavorites}>
                                    Tentar novamente
                                </button>
                            </>
                        )}
                        {favorites.status === "ready" && departments.length === 0 && (
                            <p className={styles.hint}>Nenhum departamento favorito.</p>
                        )}
                        {showFavorites && departments.map(({ id, name }) => {
                            const expanded = id === expandedDepartmentId;
                            const path = `/departments/${id}`;

                            return (
                                <div key={id}>
                                    <button
                                        className={clsx(styles.navItem, styles.departmentToggle)}
                                        type="button"
                                        title={name}
                                        aria-expanded={expanded}
                                        aria-controls={`favorite-${id}`}
                                        onClick={() => setSelection({
                                            routeId: activeDepartmentId,
                                            departmentId: expanded ? undefined : id,
                                        })}
                                    >
                                        <span className={styles.itemLabel}>{name}</span>
                                        <ChevronDown className={styles.disclosure} size={14} aria-hidden="true" />
                                    </button>

                                    <div className={styles.departmentLinks} id={`favorite-${id}`} hidden={!expanded}>
                                        {expanded && (
                                            <>
                                                <SidebarLink
                                                    to={`${path}/procedures`}
                                                    label="Procedimentos"
                                                    icon={<FileText size={15} aria-hidden="true" />}
                                                    collapsed={false}
                                                    onClick={onClose}
                                                    legacyActive={legacyProcedures?.params.departmentId === id}
                                                />
                                                <SidebarLink
                                                    to={`${path}/mind-maps`}
                                                    label="Mapas mentais"
                                                    icon={<Network size={15} aria-hidden="true" />}
                                                    collapsed={false}
                                                    onClick={onClose}
                                                />
                                                <SidebarLink
                                                    to={`${path}/arquivos`}
                                                    label="Arquivos"
                                                    icon={<Files size={15} aria-hidden="true" />}
                                                    collapsed={false}
                                                    onClick={onClose}
                                                />
                                            </>
                                        )}
                                    </div>
                                </div>
                            );
                        })}
                    </div>
                </div>

                {can("administracao.listar-usuarios") && (
                    <div className={styles.section} role="group" aria-label="Gerenciamento">
                        <h2 className={styles.sectionTitle}>Gerenciamento</h2>
                        <SidebarLink
                            to="/admin"
                            label="Administração"
                            icon={<Settings size={17} aria-hidden="true" />}
                            collapsed={collapsed}
                            onClick={onClose}
                        />
                    </div>
                )}
            </nav>

            <AccountMenu collapsed={collapsed} onClose={onClose} />
        </aside>
    );
}
