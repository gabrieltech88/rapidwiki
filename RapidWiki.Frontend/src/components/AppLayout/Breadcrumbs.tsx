import { ChevronRight } from "lucide-react";
import { Link, useLocation } from "react-router";
import { useAuth } from "@/hooks/useAuth";
import { useDepartmentFavorites } from "@/hooks/useDepartmentFavorites";
import { breadcrumbTrail } from "./breadcrumbTrail";
import styles from "./Breadcrumbs.module.css";

export function Breadcrumbs() {
    const { pathname, search } = useLocation();
    const { can } = useAuth();
    const { favorites } = useDepartmentFavorites();
    const items = breadcrumbTrail({
        pathname, search, can,
        departmentName: id => favorites.status === "ready"
            ? favorites.departments.find(item => item.id === id)?.name
            : undefined,
    });

    return (
        <nav className={styles.breadcrumbs} aria-label="Localização">
            <ol>
                {items.map(({ label, to }, index) => {
                    const current = index === items.length - 1;
                    return (
                        <li key={index}>
                            {index > 0 && <ChevronRight size={14} aria-hidden="true" />}
                            {to && !current ? <Link to={to}>{label}</Link>
                                : <span aria-current={current ? "page" : undefined}>{label}</span>}
                        </li>
                    );
                })}
            </ol>
        </nav>
    );
}
