import { Link } from "react-router";
import type { ReactNode } from "react";
import styles from "./SectionNav.module.scss";

type Section = { to: string; label: string; current: boolean; icon?: ReactNode };

export function SectionNav({ label, sections, state }: { label: string; sections: Section[]; state?: unknown }) {
    return (
        <nav className={styles.nav} aria-label={label}>
            {sections.map(({ to, label, current, icon }) => (
                <Link key={to} to={to} state={state} aria-current={current ? "page" : undefined}>
                    {icon}{label}
                </Link>
            ))}
        </nav>
    );
}
