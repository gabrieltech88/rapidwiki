import { useEffect, useRef, useState, type FormEvent } from "react";
import { Navigate, useLocation, useSearchParams } from "react-router";
import { Button, ButtonLink, Checkbox, Field, Input } from "@/design-system/Controls";
import { Badge, Callout, EmptyState } from "@/design-system/Feedback";
import { ConfirmDialog } from "@/design-system/Overlays";
import { isAxiosError } from "axios";
import { getOperationError } from "@/api/operationError";
import { useToast } from "@/contexts/ToastContext";
import { useAuth } from "@/hooks/useAuth";
import { deleteGmudOption, listGmudOptions, saveGmudOption, setGmudOptionStatus } from "@/services/gmudCatalogService";
import type { GmudCatalogInput, GmudCatalogKind, GmudCatalogOption } from "@/types/GmudCatalog";
import { useTheme } from "@/contexts/ThemeContext";
import { adminBack } from "./adminNavigation";
import styles from "./Admin.module.css";

const initial: GmudCatalogInput = { nome: "", haveraIndisponibilidade: false, impactaClientes: false };
const names = { ambiente: "Ambientes afetados", impacto: "Opções de impacto" } as const;

function CatalogPanel({ tipo }: { tipo: GmudCatalogKind }) {
    const [items, setItems] = useState<GmudCatalogOption[]>();
    const [loadError, setLoadError] = useState("");
    const [attempt, setAttempt] = useState(0);
    const [editError, setEditError] = useState("");
    const [editing, setEditing] = useState<GmudCatalogOption>();
    const [input, setInput] = useState(initial);
    const [saving, setSaving] = useState(false);
    const dialog = useRef<HTMLDialogElement>(null);
    const notify = useToast();
    const [container, setContainer] = useState<HTMLElement | null>(null);
    const [params, setParams] = useSearchParams();
    const { state } = useLocation();
    const filter = params.get("busca") ?? "";
    function updateFilter(value: string) {
        setParams(previous => {
            const next = new URLSearchParams(previous);
            if (value) next.set("busca", value);
            else next.delete("busca");
            return next;
        }, { replace: true, state });
    }
    const filtered = (items ?? []).filter(item => item.nome.toLowerCase().includes(filter.trim().toLowerCase()));


    useEffect(() => {
        const controller = new AbortController();
        void listGmudOptions(tipo, controller.signal).then(data => {
            if (!controller.signal.aborted) setItems(data);
        }).catch(error => {
            if (!controller.signal.aborted) setLoadError(getOperationError(error, "Falha ao carregar o catálogo.") ?? "");
        });
        return () => controller.abort();
    }, [tipo, attempt]);

    function remember(item: GmudCatalogOption) {
        setItems(current => [...(current ?? []).filter(row => row.id !== item.id), item]
            .sort((left, right) => left.nome.localeCompare(right.nome, "pt-BR")));
    }

    async function run(operation: () => Promise<void>, success: string, conflict: string, editing = false) {
        if (saving) return;
        setSaving(true);
        try {
            await operation();
            notify({ type: "success", message: success });
        } catch (error) {
            const message = isAxiosError(error) && error.response?.status === 409
                ? conflict : getOperationError(error, "Não foi possível concluir a operação.");
            if (message && editing) setEditError(message);
            else if (message) notify({ type: "error", message });
        } finally {
            setSaving(false);
        }
    }

    function open(item?: GmudCatalogOption) {
        setInput(item ?? initial);
        setEditing(item);
        setEditError("");
        dialog.current?.showModal();
    }

    function save(event: FormEvent<HTMLFormElement>) {
        event.preventDefault();
        const nome = input.nome.trim();
        if (!nome || saving) return;
        setEditError("");
        void run(async () => {
            remember(await saveGmudOption(tipo, { ...input, nome }, editing?.id));
            dialog.current?.close();
        }, "Opção salva.", "Confira se já existe uma opção com esse nome.", true);
    }

    return (
        <section className={styles.panel} ref={setContainer} aria-label={names[tipo]}>
            <div className={styles.categoryToolbar}>
                <h2>{names[tipo]}</h2>
                <Button type="button" variant="primary" onClick={() => open()} disabled={!items || saving}>
                    Nova opção
                </Button>
            </div>
            <Field label="Buscar opções">{props => <Input {...props} type="search" value={filter}
                onChange={event => updateFilter(event.target.value)} />}</Field>
            {loadError ? <Callout tone="danger" role="alert" title={loadError}>
                <Button onClick={() => { setLoadError(""); setAttempt(value => value + 1); }}>Tentar novamente</Button>
            </Callout> : !items ? <p role="status">Carregando opções…</p>
                : filtered.length === 0 ? <EmptyState title="Nenhuma opção encontrada"
                    description={filter ? "Experimente outro nome." : "Cadastre a primeira opção deste catálogo."} /> : (
                    <ul className={styles.categoryList}>
                        {filtered.map(item => <li className={styles.categoryRow} key={item.id}>
                            <div className={styles.stack}><strong>{item.nome}</strong><div className={styles.badges}>
                                <Badge tone={item.ativa ? "success" : "neutral"}>{item.ativa ? "Ativa" : "Inativa"}</Badge>
                                {tipo === "impacto" && <>
                                    <Badge>{item.haveraIndisponibilidade ? "Com indisponibilidade" : "Sem indisponibilidade"}</Badge>
                                    <Badge>{item.impactaClientes ? "Impacta clientes" : "Sem impacto a clientes"}</Badge>
                                </>}
                            </div></div>
                            <div className={styles.categoryActions}>
                                <Button type="button" disabled={saving}
                                    aria-label={`Editar ${item.nome}`} onClick={() => open(item)}>Editar</Button>
                                <Button type="button" disabled={saving}
                                    onClick={() => void run(async () => {
                                        remember(await setGmudOptionStatus(tipo, item.id, !item.ativa));
                                    }, item.ativa ? "Opção desativada." : "Opção reativada.",
                                    "A opção foi alterada. Recarregue a lista.")}>{item.ativa ? "Desativar" : "Reativar"}</Button>
                                <ConfirmDialog container={container} variant="danger"
                                    title="Excluir opção?" description={`“${item.nome}” será removida do catálogo.`} confirmLabel="Excluir opção"
                                    trigger={<Button variant="ghost" disabled={saving} aria-label={`Excluir ${item.nome}`}>Excluir</Button>}
                                    onConfirm={() => void run(async () => {
                                        await deleteGmudOption(tipo, item.id);
                                        setItems(current => current?.filter(row => row.id !== item.id));
                                    }, "Opção excluída.", "A opção está em uso. Desative-a para preservar o histórico.")} />
                            </div>
                        </li>)}
                    </ul>
                )}
            <dialog ref={dialog} className={styles.categoryDialog} aria-labelledby="gmud-catalog-editor"
                onCancel={event => {
                    if (saving || (input !== (editing ?? initial) && !window.confirm("Descartar alterações?"))) event.preventDefault();
                }}>
                <form className={styles.form} onSubmit={save}>
                    <h2 id="gmud-catalog-editor">{editing ? "Editar opção" : "Nova opção"}</h2>
                    <label>Nome
                        <Input required maxLength={120} autoFocus value={input.nome} disabled={saving}
                            onChange={event => setInput({ ...input, nome: event.target.value })} />
                    </label>
                    {tipo === "impacto" && <>
                        <Checkbox checked={input.haveraIndisponibilidade} disabled={saving}
                            onChange={event => setInput({ ...input, haveraIndisponibilidade: event.target.checked })}>
                            Haverá indisponibilidade
                        </Checkbox>
                        <Checkbox checked={input.impactaClientes} disabled={saving}
                            onChange={event => setInput({ ...input, impactaClientes: event.target.checked })}>
                            Pode impactar clientes
                        </Checkbox>
                    </>}
                    {editError && <Callout tone="danger" role="alert" title={editError} />}
                    <div className={styles.categoryActions}>
                        <Button type="button" disabled={saving}
                            onClick={() => {
                                if (input === (editing ?? initial) || window.confirm("Descartar alterações?")) dialog.current?.close();
                            }}>Cancelar</Button>
                        <Button type="submit" variant="primary" disabled={saving || !input.nome.trim()}>Salvar</Button>
                    </div>
                </form>
            </dialog>
        </section>
    );
}

export function GmudCatalogAdmin() {
    const { can } = useAuth();
    const canManageEnvironments = can("administracao.gerenciar-ambientes-gmud");
    const canManageImpacts = can("administracao.gerenciar-impactos-gmud");
    const { theme } = useTheme();
    const { state } = useLocation();
    const [params, setParams] = useSearchParams();
    const selected = params.get("catalogo") === "impacto" ? "impacto" : "ambiente";
    const setSelected = (tipo: GmudCatalogKind) => setParams(previous => {
        const next = new URLSearchParams(previous);
        next.set("catalogo", tipo);
        return next;
    }, { state });
    if (!canManageEnvironments && !canManageImpacts) return <Navigate to="/" replace />;
    const tipo = !canManageEnvironments ? "impacto" : !canManageImpacts ? "ambiente" : selected;
    return (
        <div className={styles.page} data-rw-theme={theme}>
            <header className={styles.header}>
                <ButtonLink variant="ghost" to={adminBack(state)}>Voltar à administração</ButtonLink>
                <h1>Catálogos de GMUD</h1>
            </header>
            {canManageEnvironments && canManageImpacts && <div className={styles.tabs}>
                <Button type="button" data-active={tipo === "ambiente"} aria-pressed={tipo === "ambiente"}
                    onClick={() => setSelected("ambiente")}>Ambientes afetados</Button>
                <Button type="button" data-active={tipo === "impacto"} aria-pressed={tipo === "impacto"}
                    onClick={() => setSelected("impacto")}>Opções de impacto</Button>
            </div>}
            <CatalogPanel key={tipo} tipo={tipo} />
        </div>
    );
}
