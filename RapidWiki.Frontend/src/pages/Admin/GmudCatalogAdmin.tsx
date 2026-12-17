import { useEffect, useRef, useState, type FormEvent } from "react";
import { Link, Navigate } from "react-router";
import { isAxiosError } from "axios";
import { getOperationError } from "@/api/operationError";
import { useToast } from "@/contexts/ToastContext";
import { useAuth } from "@/hooks/useAuth";
import { deleteGmudOption, listGmudOptions, saveGmudOption, setGmudOptionStatus } from "@/services/gmudCatalogService";
import type { GmudCatalogInput, GmudCatalogKind, GmudCatalogOption } from "@/types/GmudCatalog";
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
        <section className={styles.panel} aria-label={names[tipo]}>
            <div className={styles.categoryToolbar}>
                <h2>{names[tipo]}</h2>
                <button type="button" className={styles.primaryButton} onClick={() => open()} disabled={!items || saving}>
                    Nova opção
                </button>
            </div>
            {loadError ? <div role="alert">
                <p>{loadError}</p>
                <button type="button" onClick={() => { setLoadError(""); setAttempt(value => value + 1); }}>Tentar novamente</button>
            </div> : !items ? <p role="status">Carregando opções…</p>
                : items.length === 0 ? <p>Nenhuma opção cadastrada.</p> : (
                    <ul className={styles.categoryList}>
                        {items.map(item => <li className={styles.categoryRow} key={item.id}>
                            <div><strong>{item.nome}</strong><div>{item.ativa ? "Ativa" : "Inativa"}</div></div>
                            <div className={styles.categoryActions}>
                                <button type="button" className={styles.secondaryButton} disabled={saving}
                                    aria-label={`Editar ${item.nome}`} onClick={() => open(item)}>Editar</button>
                                <button type="button" className={styles.secondaryButton} disabled={saving}
                                    onClick={() => void run(async () => {
                                        remember(await setGmudOptionStatus(tipo, item.id, !item.ativa));
                                    }, item.ativa ? "Opção desativada." : "Opção reativada.",
                                    "A opção foi alterada. Recarregue a lista.")}>{item.ativa ? "Desativar" : "Reativar"}</button>
                                <button type="button" className={styles.secondaryButton} disabled={saving}
                                    onClick={() => {
                                        if (!window.confirm(`Excluir “${item.nome}”?`)) return;
                                        void run(async () => {
                                            await deleteGmudOption(tipo, item.id);
                                            setItems(current => current?.filter(row => row.id !== item.id));
                                        }, "Opção excluída.", "A opção está em uso. Desative-a para preservar o histórico.");
                                    }}>Excluir</button>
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
                        <input required maxLength={120} autoFocus value={input.nome} disabled={saving}
                            onChange={event => setInput({ ...input, nome: event.target.value })} />
                    </label>
                    {tipo === "impacto" && <>
                        <label><input type="checkbox" checked={input.haveraIndisponibilidade} disabled={saving}
                            onChange={event => setInput({ ...input, haveraIndisponibilidade: event.target.checked })} />
                        Haverá indisponibilidade</label>
                        <label><input type="checkbox" checked={input.impactaClientes} disabled={saving}
                            onChange={event => setInput({ ...input, impactaClientes: event.target.checked })} />
                        Pode impactar clientes</label>
                    </>}
                    {editError && <p role="alert">{editError}</p>}
                    <div className={styles.categoryActions}>
                        <button type="button" className={styles.secondaryButton} disabled={saving}
                            onClick={() => {
                                if (input === (editing ?? initial) || window.confirm("Descartar alterações?")) dialog.current?.close();
                            }}>Cancelar</button>
                        <button type="submit" className={styles.primaryButton} disabled={saving || !input.nome.trim()}>Salvar</button>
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
    const [selected, setSelected] = useState<GmudCatalogKind>("ambiente");
    if (!canManageEnvironments && !canManageImpacts) return <Navigate to="/" replace />;
    const tipo = !canManageEnvironments ? "impacto" : !canManageImpacts ? "ambiente" : selected;
    return (
        <div className={styles.page}>
            <header className={styles.header}>
                <Link to="/admin">Administração</Link>
                <h1>GMUD</h1>
            </header>
            {canManageEnvironments && canManageImpacts && <div className={styles.tabs}>
                <button type="button" data-active={tipo === "ambiente"} aria-pressed={tipo === "ambiente"}
                    onClick={() => setSelected("ambiente")}>Ambientes afetados</button>
                <button type="button" data-active={tipo === "impacto"} aria-pressed={tipo === "impacto"}
                    onClick={() => setSelected("impacto")}>Opções de impacto</button>
            </div>}
            <CatalogPanel key={tipo} tipo={tipo} />
        </div>
    );
}
