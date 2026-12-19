import { Building2 } from "lucide-react";
import type { ReactNode } from "react";
import { SectionNav } from "@/design-system/SectionNav";
import styles from "./DepartmentSections.module.css";

import { departmentSections } from "./sectionLinks";

export function DepartmentHeader({ departmentId, name, active, action }: {
    departmentId: string;
    name: string;
    active: typeof departmentSections[number]["segment"];
    action?: ReactNode;
}) {
    const path = `/departments/${encodeURIComponent(departmentId)}`;
    return (
        <header className={styles.header}>
            <div className={styles.heading}>
                <div className={styles.identity}>
                    <span className={styles.icon}><Building2 size={21} aria-hidden="true" /></span>
                    <h1>{name}</h1>
                </div>
                {action}
            </div>
            <SectionNav label="Documentação do departamento" sections={departmentSections.map(({ segment, label, Icon }) => ({
                to: `${path}/${segment}`, label, current: segment === active, icon: <Icon size={16} aria-hidden="true" />,
            }))} />
        </header>
    );
}

export function DraftSections({ active }: { active: "procedures" | "mind-maps" }) {
    return <SectionNav label="Tipos de rascunho" sections={departmentSections.slice(0, 2).map(({ segment, label, Icon }) => ({
        to: segment === "procedures" ? "/drafts" : "/drafts/mind-maps",
        label, current: segment === active, icon: <Icon size={16} aria-hidden="true" />,
    }))} />;
}
