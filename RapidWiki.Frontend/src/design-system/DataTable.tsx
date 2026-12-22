import { ChevronLeft, ChevronRight } from "lucide-react";
import type { ReactNode } from "react";
import { Button } from "./Controls";
import styles from "./DataTable.module.scss";

export function DataTable({ caption, children }: { caption: string; children: ReactNode }) {
    return (
        <div className={styles.frame} role="region" aria-label={caption} tabIndex={0}>
            <table className={styles.table}>
                <caption className={styles.caption}>{caption}</caption>
                {children}
            </table>
        </div>
    );
}

export function Pagination({ page, totalPages, hasNext, onChange, label = "Paginação" }: {
    page: number;
    totalPages?: number;
    hasNext?: boolean;
    onChange: (page: number) => void;
    label?: string;
}) {
    return (
        <nav aria-label={label} className={styles.pagination}>
            <Button iconOnly aria-label="Página anterior" aria-disabled={page <= 1} onClick={() => onChange(page - 1)}>
                <ChevronLeft size={18} aria-hidden="true" />
            </Button>
            <span className={styles.page} role="status" aria-atomic="true">
                Página <strong>{page}</strong>{totalPages !== undefined && ` de ${totalPages}`}
            </span>
            <Button iconOnly aria-label="Próxima página" aria-disabled={!(hasNext ?? (totalPages !== undefined && page < totalPages))} onClick={() => onChange(page + 1)}>
                <ChevronRight size={18} aria-hidden="true" />
            </Button>
        </nav>
    );
}
