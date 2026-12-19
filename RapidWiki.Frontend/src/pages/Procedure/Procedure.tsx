import { PublishedVersionTabs } from "@/components/PublishedVersions/PublishedVersions";
import { ArrowLeft, Download, Files, Pencil, Trash2 } from "lucide-react";
import { useEffect, useRef, useState } from "react";
import { Link, useLocation, useNavigate, useParams } from "react-router";
import { getOperationError } from "@/api/operationError";
import { useTheme } from "@/contexts/ThemeContext";
import { useToast } from "@/contexts/ToastContext";
import { Button, ButtonLink } from "@/design-system/Controls";
import { Badge, Callout } from "@/design-system/Feedback";
import { ConfirmDialog } from "@/design-system/Overlays";
import { useAuth } from "@/hooks/useAuth";
import { procedureListBack } from "@/routes/contentNavigation";
import { deleteProcedure, downloadProcedurePdf, getProcedureById } from "@/services/procedureService";
import type { ProcedureDetails } from "@/types/Procedure";
import { ProcedureContent } from "./ProcedureContent";
import styles from "./Procedure.module.css";

export function Procedure() {
    const { procedureId } = useParams();
    const { state } = useLocation();
    const navigate = useNavigate();
    const { theme } = useTheme();
    const notify = useToast();
    const { hasRole, can } = useAuth();
    const canEdit = can("procedimentos.consultar-edicao") &&
        can("procedimentos.atualizar") && (hasRole("Admin") || hasRole("Editor"));
    const [container, setContainer] = useState<HTMLElement | null>(null);
    const [retry, setRetry] = useState(0);
    const [loaded, setLoaded] = useState<{ key: string; procedure?: ProcedureDetails | null }>();
    const [deleting, setDeleting] = useState(false);
    const [exporting, setExporting] = useState(false);
    const exportRequest = useRef<AbortController | null>(null);
    const key = JSON.stringify([procedureId, retry]);
    const current = loaded?.key === key ? loaded : undefined;
    const procedure = current?.procedure;
    const origin = procedureListBack(state);
    const primaryDepartment = procedure?.departments[0];
    const back = origin ?? (primaryDepartment ? `/departments/${primaryDepartment.id}/procedures` : "/");

    useEffect(() => () => exportRequest.current?.abort(), [procedureId]);

    useEffect(() => {
        if (!procedureId) return;
        const controller = new AbortController();
        getProcedureById(procedureId, controller.signal).then(procedure => {
            if (!controller.signal.aborted) setLoaded({ key, procedure });
        }).catch(() => {
            if (!controller.signal.aborted) setLoaded({ key });
        });
        return () => controller.abort();
    }, [key, procedureId]);

    async function handleExportPdf() {
        if (!procedure || exportRequest.current) return;
        const request = new AbortController();
        exportRequest.current = request;
        setExporting(true);
        try {
            await downloadProcedurePdf(procedure.id, request.signal);
            if (!request.signal.aborted) notify({ type: "success", message: "PDF exportado com sucesso." });
        } catch (error) {
            const message = getOperationError(error, "Não foi possível exportar o PDF.");
            if (!request.signal.aborted && message) notify({ type: "error", message });
        } finally {
            exportRequest.current = null;
            setExporting(false);
        }
    }

    async function handleDelete() {
        if (!procedure || deleting) return;
        setDeleting(true);
        try {
            await deleteProcedure(procedure.id);
            notify({ type: "success", message: "Procedimento excluído com sucesso." });
            navigate(back, { replace: true });
        } catch (error) {
            const message = getOperationError(error, "Não foi possível excluir o procedimento.");
            if (message) notify({ type: "error", message });
        } finally {
            setDeleting(false);
        }
    }

    return (
        <article className={styles.page} data-rw-theme={theme} ref={setContainer}>
            <ButtonLink to={back} variant="ghost">
                <ArrowLeft size={16} aria-hidden="true" /> {origin || primaryDepartment ? "Voltar à lista" : "Voltar ao início"}
            </ButtonLink>
            {procedureId && !current ? <p role="status">Carregando procedimento…</p>
                : !procedure ? <Callout tone="danger" role="alert"
                    title={current && current.procedure === undefined ? "Não foi possível carregar o procedimento." : "Procedimento indisponível."}>
                    {current && current.procedure === undefined && <Button onClick={() => setRetry(value => value + 1)}>Tentar novamente</Button>}
                </Callout>
                : <>
                    <header className={styles.readHeader}>
                        <div>
                            <div className={styles.readTitle}>
                                <h1>{procedure.title}</h1>
                                <Badge tone={procedure.status === "Publicado" ? "success" : "warning"}>{procedure.status}</Badge>
                            </div>
                            {procedure.description && <p>{procedure.description}</p>}
                            <p className={styles.readMeta}>{procedure.writerName} · Criado em {procedure.createdAt} · Atualizado em {procedure.lastUpdate}</p>
                            {procedure.departments.length > 0 && <ul className={styles.readDepartments} aria-label="Departamentos">
                                {procedure.departments.map(department => <li key={department.id}>
                                    <Link to={`/departments/${department.id}/procedures`}>{department.name}</Link>
                                </li>)}
                            </ul>}
                        </div>
                        <div className={styles.readActions}>
                            <Button loading={exporting} onClick={handleExportPdf}>
                                {!exporting && <Download size={16} aria-hidden="true" />} {exporting ? "Exportando PDF…" : "Exportar PDF"}
                            </Button>
                            {canEdit && <>
                                <ButtonLink variant="primary" to={`/procedures/${procedure.id}/edit`} state={state}><Pencil size={16} aria-hidden="true" /> Editar</ButtonLink>
                                <ConfirmDialog container={container} variant="danger"
                                    trigger={<Button variant="ghost" loading={deleting}><Trash2 size={16} aria-hidden="true" /> Excluir</Button>}
                                    title="Excluir procedimento?" description={`“${procedure.title}” e qualquer rascunho vinculado serão removidos permanentemente.`}
                                    confirmLabel="Excluir procedimento" onConfirm={() => void handleDelete()} />
                            </>}
                        </div>
                    </header>
                    {procedure.status === "Publicado" ? <PublishedVersionTabs path={`/procedimento/${procedure.id}/versoes`}
                        renderVersion={version => <ProcedureContent content={version.conteudo} />}>
                        <ProcedureContent content={procedure.content} />
                    </PublishedVersionTabs> : <ProcedureContent content={procedure.content} />}
                    {can("arquivos.listar") && procedure.departments.length > 0 &&
                        <section className={styles.relatedFiles} aria-labelledby="procedure-files">
                            <h2 id="procedure-files">Arquivos dos departamentos</h2>
                            <div className={styles.readActions}>
                                {procedure.departments.map(department => <ButtonLink key={department.id}
                                    variant="ghost" to={`/departments/${department.id}/arquivos`}>
                                    <Files size={16} aria-hidden="true" /> {department.name}
                                </ButtonLink>)}
                            </div>
                        </section>}
                </>}
        </article>
    );
}
