import clsx from "clsx";
import { CircleAlert, CircleCheck, Info, SearchX, TriangleAlert } from "lucide-react";
import type { ReactNode } from "react";
import styles from "./Feedback.module.scss";

const icons = { info: Info, success: CircleCheck, warning: TriangleAlert, danger: CircleAlert };
type Tone = keyof typeof icons;

export function Badge({ tone = "neutral", children }: { tone?: Tone | "neutral"; children: ReactNode }) {
    return <span className={clsx(styles.badge, styles[tone])}>{children}</span>;
}

interface CalloutProps {
    tone?: Tone;
    title: string;
    children?: ReactNode;
    role?: "status" | "alert";
}

export function Callout({ tone = "info", title, children, role }: CalloutProps) {
    const Icon = icons[tone];
    return (
        <div className={clsx(styles.callout, styles[tone])} role={role}>
            <Icon aria-hidden="true" size={19} />
            <div>
                <strong>{title}</strong>
                {children && <div className={styles.description}>{children}</div>}
            </div>
        </div>
    );
}

export function EmptyState({ title, description, action }: { title: string; description: string; action?: ReactNode }) {
    return (
        <div className={styles.empty}>
            <SearchX size={22} aria-hidden="true" />
            <strong>{title}</strong>
            <p>{description}</p>
            {action}
        </div>
    );
}
