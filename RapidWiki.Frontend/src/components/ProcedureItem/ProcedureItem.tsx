import { ArrowRight } from "lucide-react";
import { useId } from "react";
import { Link, useLocation } from "react-router";
import { Badge } from "@/design-system/Feedback";
import { procedureListOrigin } from "@/routes/contentNavigation";
import type { Procedure } from "@/types/Procedure";
import styles from "./ProcedureItem.module.css";

export function ProcedureItem({ procedure }: { procedure: Procedure }) {
    const location = useLocation();
    const titleId = useId();

    return (
        <Link to={`/procedures/${procedure.id}`} state={procedureListOrigin(location)} className={styles.link} aria-labelledby={titleId}>
            <article className={styles.procedure}>
                <div className={styles.titleRow}>
                    <h3 id={titleId}>{procedure.title}</h3>
                    <Badge tone={procedure.status === "Publicado" ? "success" : "neutral"}>{procedure.status}</Badge>
                    <ArrowRight size={17} aria-hidden="true" />
                </div>
                {procedure.description && <p className={styles.description}>{procedure.description}</p>}
                <p className={styles.metadata}>Atualizado em {procedure.lastUpdate}</p>
            </article>
        </Link>
    );
}
