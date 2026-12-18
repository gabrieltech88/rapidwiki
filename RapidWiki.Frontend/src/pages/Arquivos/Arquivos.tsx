import { Download, FileText, Plus, Trash2 } from "lucide-react";
import { useEffect, useState, type FormEvent } from "react";
import { useParams, useSearchParams } from "react-router";
import { getOperationError } from "@/api/operationError";
import { ContentVisibilityEditor } from "@/components/ContentVisibility/ContentVisibility";
import { DepartmentSections } from "@/components/DepartmentSections/DepartmentSections";
import { useTheme } from "@/contexts/ThemeContext";
import { useToast } from "@/contexts/ToastContext";
import { Button, ButtonLink, Field, Input } from "@/design-system/Controls";
import { Pagination } from "@/design-system/DataTable";
import { Badge, Callout, EmptyState } from "@/design-system/Feedback";
import { ConfirmDialog } from "@/design-system/Overlays";
import { useAuth } from "@/hooks/useAuth";
import { listPage, withListPage } from "@/routes/contentNavigation";
import { deleteArquivo, downloadArquivo, getArquivos } from "@/services/arquivoService";
import { getDepartmentById } from "@/services/departmentService";
import type { Arquivo } from "@/types/Arquivo";
import styles from "./Arquivos.module.css";

const fileNumber = new Intl.NumberFormat("pt-BR", { maximumFractionDigits: 1 });
const dateFormat = new Intl.DateTimeFormat("pt-BR", { dateStyle: "short" });

function formatFileSize(bytes: number) {
    if (bytes < 1024) return `${bytes} B`;
    return bytes < 1024 ** 2 ? `${fileNumber.format(bytes / 1024)} KB` : `${fileNumber.format(bytes / 1024 ** 2)} MB`;
}

export function Arquivos() {
    const { theme } = useTheme();
    const notify = useToast();
    const { departmentId = "" } = useParams();
    const { hasRole, can } = useAuth();
    const canUpload = can("arquivos.enviar") && (hasRole("Admin") || hasRole("Editor"));
    const canDelete = can("arquivos.excluir") && hasRole("Admin");
    const [params, setParams] = useSearchParams();
    const search = params.get("q") ?? "";
    const [input, setInput] = useState({ search, value: search });
    const searchInput = input.search === search ? input.value : search;
    const page = listPage(params);
    const [container, setContainer] = useState<HTMLDivElement | null>(null);
    const [retry, setRetry] = useState(0);
    const [busy, setBusy] = useState<{ id: string; action: "download" | "delete" }>();
    const [department, setDepartment] = useState<{
        id: string; data?: Awaited<ReturnType<typeof getDepartmentById>>;
    }>();
    const [result, setResult] = useState<{
        key: string; data?: Awaited<ReturnType<typeof getArquivos>>;
    }>();
    const key = JSON.stringify([departmentId, search, page, retry]);
    const current = result?.key === key ? result : undefined;
    const data = current?.data;

    useEffect(() => {
        let active = true;
        getDepartmentById(departmentId).then(data => {
            if (active) setDepartment({ id: departmentId, data });
        }).catch(() => {
            if (active) setDepartment({ id: departmentId });
        });
        return () => { active = false; };
    }, [departmentId]);

    useEffect(() => {
        let active = true;
        getArquivos(page, search, departmentId).then(data => {
            if (active) setResult({ key, data });
        }).catch(() => {
            if (active) setResult({ key });
        });
        return () => { active = false; };
    }, [departmentId, search, page, key]);

    function changeSearch(value: string) {
        setInput({ search: value, value });
        const next = withListPage(params, 1);
        if (value) next.set("q", value);
        else next.delete("q");
        setParams(next);
    }

    function submitSearch(event: FormEvent<HTMLFormElement>) {
        event.preventDefault();
        changeSearch(String(new FormData(event.currentTarget).get("q") ?? "").trim());
    }

    async function perform(file: Arquivo, action: "download" | "delete") {
        if (busy) return;
        setBusy({ id: file.id, action });
        try {
            if (action === "download") {
                await downloadArquivo(file.id, file.name);
                notify({ type: "success", message: "Download do arquivo iniciado." });
            } else {
                await deleteArquivo(file.id);
                notify({ type: "success", message: "Arquivo excluído com sucesso." });
                setRetry(value => value + 1);
            }
        } catch (error) {
            const message = getOperationError(error, action === "download"
                ? "Não foi possível baixar o arquivo." : "Não foi possível excluir o arquivo.");
            if (message) notify({ type: "error", message });
        } finally {
            setBusy(undefined);
        }
    }

    const upload = withListPage(new URLSearchParams({ departmentId }), page);
    if (search) upload.set("q", search);
    const changePage = (value: number) => setParams(withListPage(params, value));

    return (
        <div className={styles.page} data-rw-theme={theme} ref={setContainer}>
            {department?.id !== departmentId ? <p role="status">Carregando departamento…</p>
                : !department.data ? <Callout tone="danger" role="alert" title="Departamento indisponível." />
                : <>
                    <header className={styles.header}>
                        <div><p>{department.data.name}</p><h1>Arquivos</h1></div>
                        {canUpload && <ButtonLink variant="primary" to={`/arquivos/novo?${upload}`}>
                            <Plus size={17} aria-hidden="true" /> Adicionar arquivo
                        </ButtonLink>}
                    </header>
                    <DepartmentSections departmentId={departmentId} active="arquivos" />
                    <form className={styles.search} role="search" aria-label="Arquivos do departamento" onSubmit={submitSearch}>
                        <Field label="Buscar arquivos">
                            {props => <Input {...props} name="q" type="search" value={searchInput}
                            onChange={event => setInput({ search, value: event.target.value })} />}
                        </Field>
                        <Button type="submit">Buscar</Button>
                        {search && <Button variant="ghost" onClick={() => changeSearch("")}>Limpar busca</Button>}
                    </form>
                    <p role="status" className={styles.count}>
                        {!current ? "Carregando arquivos…" : data ? `${data.totalItems} arquivo(s)` : ""}
                    </p>
                    {current && (data ? data.items.length ? <ul className={styles.list}>
                        {data.items.map(file => {
                            const date = new Date(file.createdAt);
                            return <li key={file.id} className={styles.file}>
                                <FileText size={21} className={styles.icon} aria-hidden="true" />
                                <div className={styles.fileContent}>
                                    <h2>{file.name}</h2>
                                    <div className={styles.meta}>
                                        {file.type && <Badge>{file.type.toUpperCase()}</Badge>}
                                        <span>{formatFileSize(file.sizeBytes)}</span>
                                        <span>Adicionado em {Number.isNaN(date.getTime()) ? file.createdAt : dateFormat.format(date)}</span>
                                    </div>
                                    {hasRole("Admin") && file.departments.length > 0 &&
                                        <p className={styles.departments}>Departamentos: {file.departments.map(item => item.name).join(", ")}</p>}
                                </div>
                                <div className={styles.actions}>
                                    <Button onClick={() => void perform(file, "download")} disabled={!!busy && busy.id !== file.id}
                                        loading={busy?.id === file.id && busy.action === "download"}
                                        aria-disabled={busy?.id === file.id && busy.action === "delete"} aria-label={`Baixar ${file.name}`}>
                                        <Download size={17} aria-hidden="true" /> Baixar
                                    </Button>
                                    {canUpload && <ContentVisibilityEditor kind="arquivos" id={file.id} />}
                                    {canDelete && <ConfirmDialog container={container} variant="danger"
                                        trigger={<Button variant="ghost" disabled={!!busy} aria-label={`Excluir ${file.name}`}>
                                            <Trash2 size={17} aria-hidden="true" /> Excluir
                                        </Button>}
                                        title="Excluir arquivo?" description={`“${file.name}” será removido permanentemente.`}
                                        confirmLabel="Excluir arquivo" onConfirm={() => void perform(file, "delete")} />}
                                </div>
                            </li>;
                        })}
                    </ul> : <EmptyState title="Nenhum arquivo encontrado"
                        description={search ? "Experimente outro termo ou limpe a busca." : "Os arquivos disponíveis neste departamento aparecem aqui."}
                        action={page > 1 ? <Button onClick={() => changePage(Math.max(data.totalPages, 1))}>Voltar à última página</Button>
                            : search ? <Button onClick={() => changeSearch("")}>Limpar busca</Button> : undefined} />
                        : <Callout tone="danger" role="alert" title="Não foi possível carregar os arquivos.">
                            <Button onClick={() => setRetry(value => value + 1)}>Tentar novamente</Button>
                        </Callout>)}
                    {data && data.totalPages > 1 && page <= data.totalPages &&
                        <Pagination page={page} totalPages={data.totalPages} onChange={changePage} label="Páginas de arquivos" />}
                </>}
        </div>
    );
}
