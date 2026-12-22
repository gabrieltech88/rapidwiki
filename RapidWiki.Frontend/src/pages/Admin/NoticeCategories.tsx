import { useSearchParams } from "react-router";
import { useEffect, useRef, useState, type FormEvent } from "react";
import { Button, Field, Input } from "@/design-system/Controls";
import { Badge, Callout, EmptyState } from "@/design-system/Feedback";
import { ConfirmDialog } from "@/design-system/Overlays";
import { isAxiosError } from "axios";
import { getOperationError } from "@/api/operationError";
import { useToast } from "@/contexts/ToastContext";
import {
    deleteNoticeCategory,
    listNoticeCategories,
    saveNoticeCategory,
    setNoticeCategoryStatus,
} from "@/services/noticeCategoryService";
import type { NoticeCategory } from "@/types/NoticeCategory";
import styles from "./Admin.module.css";

const NAME_MAX_LENGTH = 100;

export function NoticeCategories() {
    const notify = useToast();
    const [container, setContainer] = useState<HTMLElement | null>(null);
    const [params, setParams] = useSearchParams();
    const filter = params.get("categoria") ?? "";
    function updateFilter(value: string) {
        setParams(previous => {
            const next = new URLSearchParams(previous);
            if (value) next.set("categoria", value);
            else next.delete("categoria");
            return next;
        }, { replace: true });
    }

    const dialog = useRef<HTMLDialogElement>(null);
    const [categories, setCategories] = useState<NoticeCategory[]>([]);
    const filtered = categories.filter(item => item.nome.toLowerCase().includes(filter.trim().toLowerCase()));
    const [loading, setLoading] = useState(true);
    const [loadError, setLoadError] = useState<string | null>(null);
    const [attempt, setAttempt] = useState(0);
    const [editing, setEditing] = useState<NoticeCategory>();
    const [name, setName] = useState("");
    const [editorError, setEditorError] = useState<string | null>(null);
    const [saving, setSaving] = useState(false);

    useEffect(() => {
        const request = new AbortController();
        void listNoticeCategories(request.signal).then(data => {
            if (request.signal.aborted) return;
            setCategories(data);
            setLoading(false);
        }).catch(error => {
            if (request.signal.aborted) return;
            setLoadError(getOperationError(error, "Não foi possível carregar as categorias."));
            setLoading(false);
        });
        return () => request.abort();
    }, [attempt]);

    function openEditor(category?: NoticeCategory) {
        setEditing(category);
        setName(category?.nome ?? "");
        setEditorError(null);
        dialog.current?.showModal();
    }

    function remember(category: NoticeCategory) {
        setCategories(current => [...current.filter(item => item.id !== category.id), category]
            .sort((left, right) => left.nome.localeCompare(right.nome, "pt-BR")));
    }

    async function apply(operation: () => Promise<void>, success: string, conflict: string,
        onError?: (message: string) => void) {
        if (saving) return;
        setSaving(true);
        try {
            await operation();
            notify({ type: "success", message: success });
        } catch (error) {
            const message = isAxiosError(error) && error.response?.status === 409
                ? conflict
                : getOperationError(error, "Não foi possível salvar a alteração.");
            if (message) {
                if (onError) onError(message);
                else notify({ type: "error", message });
            }
        } finally {
            setSaving(false);
        }
    }

    function save(event: FormEvent<HTMLFormElement>) {
        event.preventDefault();
        const trimmed = name.trim();
        if (saving || !trimmed || trimmed.length > NAME_MAX_LENGTH) return;

        setEditorError(null);
        void apply(async () => {
            remember(await saveNoticeCategory(trimmed, editing?.id));
            dialog.current?.close();
        }, editing ? "Categoria atualizada." : "Categoria criada.",
        "Confira se já existe uma categoria com esse nome ou atualize a lista.", setEditorError);
    }

    function changeStatus(category: NoticeCategory) {
        void apply(async () => {
            remember(await setNoticeCategoryStatus(category.id, !category.ativa));
        }, category.ativa ? "Categoria desativada." : "Categoria reativada.",
        "A categoria foi alterada. Atualize a lista e tente novamente.");
    }

    function remove(category: NoticeCategory) {
        void apply(async () => {
            await deleteNoticeCategory(category.id);
            setCategories(current => current.filter(item => item.id !== category.id));
        }, "Categoria excluída.",
        "Não foi possível excluir a categoria. Se estiver em uso, desative-a para preservar os avisos.");
    }

    function reload() {
        setLoadError(null);
        setLoading(true);
        setAttempt(current => current + 1);
    }

    return (
        <section className={styles.panel} ref={setContainer} aria-labelledby="notice-categories-title">
            <div className={styles.categoryToolbar}>
                <h2 id="notice-categories-title">Categorias de avisos</h2>
                <div className={styles.categoryActions}>
                    {!loadError && <Button disabled={loading || saving} onClick={reload}>Atualizar lista</Button>}
                    <Button type="button" variant="primary" disabled={loading || !!loadError || saving}
                        onClick={() => openEditor()}>
                        Nova categoria
                    </Button>
                </div>
            </div>
            <Field label="Buscar categorias">{props => <Input {...props} type="search" value={filter}
                onChange={event => updateFilter(event.target.value)} />}</Field>
            {loading ? <p className={styles.panelMessage} role="status">Carregando categorias…</p>
                : loadError ? <Callout tone="danger" role="alert" title={loadError}>
                    <Button disabled={saving} onClick={reload}>Tentar novamente</Button>
                </Callout>
                    : filtered.length === 0 ? <EmptyState title="Nenhuma categoria encontrada"
                        description={filter ? "Experimente outro nome." : "Cadastre uma categoria para organizar os avisos."} />
                        : <ul className={styles.categoryList}>
                            {filtered.map(category => (
                                <li className={styles.categoryRow} key={category.id}>
                                    <div>
                                        <strong>{category.nome}</strong>
                                        <div><Badge tone={category.ativa ? "success" : "neutral"}>{category.ativa ? "Ativa" : "Inativa"}</Badge></div>
                                    </div>
                                    <div className={styles.categoryActions}>
                                        <Button type="button" disabled={saving}
                                            aria-label={`Editar ${category.nome}`} onClick={() => openEditor(category)}>
                                            Editar
                                        </Button>
                                        <Button type="button" disabled={saving}
                                            aria-label={`${category.ativa ? "Desativar" : "Reativar"} ${category.nome}`}
                                            onClick={() => changeStatus(category)}>
                                            {category.ativa ? "Desativar" : "Reativar"}
                                        </Button>
                                        <ConfirmDialog container={container} variant="danger"
                                            title="Excluir categoria?" description={`“${category.nome}” será removida se estiver sem uso.`}
                                            confirmLabel="Excluir categoria"
                                            trigger={<Button variant="ghost" disabled={saving} aria-label={`Excluir ${category.nome}`}>Excluir</Button>}
                                            onConfirm={() => remove(category)} />
                                    </div>
                                </li>
                            ))}
                        </ul>}

            <dialog ref={dialog} className={styles.categoryDialog} aria-labelledby="notice-category-editor"
                onCancel={event => {
                    if (saving || (name !== (editing?.nome ?? "") && !window.confirm("Descartar alterações?"))) {
                        event.preventDefault();
                    }
                }}>
                <form className={styles.form} onSubmit={save}>
                    <h2 id="notice-category-editor">{editing ? "Editar categoria" : "Nova categoria"}</h2>
                    <label>
                        Nome
                        <Input required maxLength={NAME_MAX_LENGTH} value={name} disabled={saving}
                            onChange={event => setName(event.target.value)} />
                    </label>
                    {editorError && <Callout tone="danger" role="alert" title={editorError} />}
                    <div className={styles.categoryActions}>
                        <Button type="button" disabled={saving}
                            onClick={() => dialog.current?.close()}>Cancelar</Button>
                        <Button type="submit" variant="primary" disabled={saving || !name.trim()}>
                            {saving ? "Salvando…" : "Salvar"}
                        </Button>
                    </div>
                </form>
            </dialog>
        </section>
    );
}
