import { useEffect, useRef, useState, type FormEvent } from "react";
import { Navigate, useLocation, useSearchParams } from "react-router";
import { Button, ButtonLink, Checkbox, Field, Input, Textarea } from "@/design-system/Controls";
import { Badge, Callout, EmptyState } from "@/design-system/Feedback";
import { ConfirmDialog } from "@/design-system/Overlays";
import { isAxiosError } from "axios";
import { getOperationError } from "@/api/operationError";
import { useToast } from "@/contexts/ToastContext";
import { useAuth } from "@/hooks/useAuth";
import {
    deleteGmudOption, listGmudOptions, listGmudTypes, saveGmudOption, setGmudOptionStatus,
    setGmudTypeStatus, updateGmudType,
} from "@/services/gmudCatalogService";
import type { GmudCatalogInput, GmudCatalogKind } from "@/types/GmudCatalog";
import { useTheme } from "@/contexts/ThemeContext";
import { adminBack } from "./adminNavigation";
import styles from "./Admin.module.css";

type CatalogTab = GmudCatalogKind | "tipos";
type CatalogInput = Pick<GmudCatalogInput, "nome"> & Partial<Omit<GmudCatalogInput, "nome">> & { descricao?: string };
type CatalogItem = CatalogInput & { id: string; ativa: boolean };

const initial: CatalogInput = { nome: "" };
const names = { ambiente: "Ambientes afetados", impacto: "Opções de impacto", tipos: "Tipos de GMUD" } as const;

function CatalogPanel({ tipo }: { tipo: CatalogTab }) {
    const isTypes = tipo === "tipos";
    const [items, setItems] = useState<CatalogItem[]>();
    const [loadError, setLoadError] = useState("");
    const [attempt, setAttempt] = useState(0);
    const [editError, setEditError] = useState("");
    const [editing, setEditing] = useState<CatalogItem>();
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
        const request = tipo === "tipos" ? listGmudTypes(controller.signal) : listGmudOptions(tipo, controller.signal);
        void request.then(data => {
            if (!controller.signal.aborted) setItems(data);
        }).catch(error => {
            if (!controller.signal.aborted) setLoadError(getOperationError(error, "Falha ao carregar o catálogo.") ?? "");
        });
        return () => controller.abort();
    }, [tipo, attempt]);

    function remember(item: CatalogItem) {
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

    function open(item?: CatalogItem) {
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
        if (tipo === "tipos") {
            if (!editing) return;
            const { id } = editing;
            void run(async () => {
                remember(await updateGmudType(id, nome, input.descricao?.trim() ?? ""));
                dialog.current?.close();
            }, "Tipo salvo.", "O tipo foi alterado. Recarregue a lista.", true);
            return;
        }

        void run(async () => {
            remember(await saveGmudOption(tipo, {
                nome,
                haveraIndisponibilidade: input.haveraIndisponibilidade ?? false,
                impactaClientes: input.impactaClientes ?? false,
            }, editing?.id));
            dialog.current?.close();
        }, "Opção salva.", "Confira se já existe uma opção com esse nome.", true);
    }

    return (
        <section className={styles.panel} ref={setContainer} aria-label={names[tipo]}>
            <div className={styles.categoryToolbar}>
                <h2>{names[tipo]}</h2>
                {!isTypes && <Button type="button" variant="primary" onClick={() => open()} disabled={!items || saving}>
                    Nova opção
                </Button>}
            </div>
            <Field label={isTypes ? "Buscar tipos" : "Buscar opções"}>{props => <Input {...props} type="search" value={filter}
                onChange={event => updateFilter(event.target.value)} />}</Field>
            {loadError ? <Callout tone="danger" role="alert" title={loadError}>
                <Button onClick={() => { setLoadError(""); setAttempt(value => value + 1); }}>Tentar novamente</Button>
            </Callout> : !items ? <p role="status">Carregando catálogo…</p>
                : filtered.length === 0 ? <EmptyState title={isTypes ? "Nenhum tipo encontrado" : "Nenhuma opção encontrada"}
                    description={filter ? "Experimente outro nome." : isTypes ? "Recarregue a página." : "Cadastre a primeira opção deste catálogo."} /> : (
                    <ul className={styles.categoryList}>
                        {filtered.map(item => <li className={styles.categoryRow} key={item.id}>
                            <div className={styles.stack}><strong>{item.nome}</strong>
                                {item.descricao && <span>{item.descricao}</span>}
                                <div className={styles.badges}>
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
                                        remember(tipo === "tipos"
                                            ? await setGmudTypeStatus(item.id, !item.ativa)
                                            : await setGmudOptionStatus(tipo, item.id, !item.ativa));
                                    }, item.ativa ? "Desativação salva." : "Reativação salva.",
                                    "O catálogo foi alterado. Recarregue a lista.")}>{item.ativa ? "Desativar" : "Reativar"}</Button>
                                {tipo !== "tipos" && <ConfirmDialog container={container} variant="danger"
                                    title="Excluir opção?" description={`“${item.nome}” será removida do catálogo.`} confirmLabel="Excluir opção"
                                    trigger={<Button variant="ghost" disabled={saving} aria-label={`Excluir ${item.nome}`}>Excluir</Button>}
                                    onConfirm={() => void run(async () => {
                                        await deleteGmudOption(tipo, item.id);
                                        setItems(current => current?.filter(row => row.id !== item.id));
                                    }, "Opção excluída.", "A opção está em uso. Desative-a para preservar o histórico.")} />}
                            </div>
                        </li>)}
                    </ul>
                )}
            <dialog ref={dialog} className={styles.categoryDialog} aria-labelledby="gmud-catalog-editor"
                onCancel={event => {
                    if (saving || (input !== (editing ?? initial) && !window.confirm("Descartar alterações?"))) event.preventDefault();
                }}>
                <form className={styles.form} onSubmit={save}>
                    <h2 id="gmud-catalog-editor">{isTypes ? "Editar tipo de GMUD" : editing ? "Editar opção" : "Nova opção"}</h2>
                    <label>Nome
                        <Input required maxLength={120} autoFocus value={input.nome} disabled={saving}
                            onChange={event => setInput({ ...input, nome: event.target.value })} />
                    </label>
                    {isTypes && <Field label="Descrição">{props => (
                        <Textarea {...props} maxLength={500} rows={3} value={input.descricao ?? ""} disabled={saving}
                            onChange={event => setInput({ ...input, descricao: event.target.value })} />
                    )}</Field>}
                    {tipo === "impacto" && <>
                        <Checkbox checked={input.haveraIndisponibilidade ?? false} disabled={saving}
                            onChange={event => setInput({ ...input, haveraIndisponibilidade: event.target.checked })}>
                            Haverá indisponibilidade
                        </Checkbox>
                        <Checkbox checked={input.impactaClientes ?? false} disabled={saving}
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
    const tabs: CatalogTab[] = [];
    if (can("administracao.gerenciar-ambientes-gmud")) tabs.push("ambiente");
    if (can("administracao.gerenciar-impactos-gmud")) tabs.push("impacto");
    if (can("administracao.gerenciar-tipos-gmud")) tabs.push("tipos");
    const { theme } = useTheme();
    const { state } = useLocation();
    const [params, setParams] = useSearchParams();
    const tipo = tabs.find(tab => tab === params.get("catalogo")) ?? tabs[0];
    const setSelected = (tipo: CatalogTab) => setParams(previous => {
        const next = new URLSearchParams(previous);
        next.set("catalogo", tipo);
        return next;
    }, { state });
    if (!tipo) return <Navigate to="/" replace />;
    return (
        <div className={styles.page} data-rw-theme={theme}>
            <header className={styles.header}>
                <ButtonLink variant="ghost" to={adminBack(state)}>Voltar à administração</ButtonLink>
                <h1>Catálogos de GMUD</h1>
            </header>
            {tabs.length > 1 && <div className={styles.tabs}>
                {tabs.map(tab => <Button key={tab} type="button" data-active={tipo === tab} aria-pressed={tipo === tab}
                    onClick={() => setSelected(tab)}>{names[tab]}</Button>)}
            </div>}
            <CatalogPanel key={tipo} tipo={tipo} />
        </div>
    );
}
