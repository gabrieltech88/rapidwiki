import { useEffect, useRef, useState, type FormEvent } from "react";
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
    const dialog = useRef<HTMLDialogElement>(null);
    const [categories, setCategories] = useState<NoticeCategory[]>([]);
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
        if (!window.confirm(`Excluir a categoria “${category.nome}”?`)) return;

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
        <section className={styles.panel} aria-labelledby="notice-categories-title">
            <div className={styles.categoryToolbar}>
                <h2 id="notice-categories-title">Categorias de avisos</h2>
                <div className={styles.categoryActions}>
                    <button type="button" className={styles.secondaryButton} disabled={loading || saving}
                        onClick={reload}>
                        {loadError ? "Tentar novamente" : "Atualizar lista"}
                    </button>
                    <button type="button" className={styles.primaryButton} disabled={loading || !!loadError || saving}
                        onClick={() => openEditor()}>
                        Nova categoria
                    </button>
                </div>
            </div>
            {loading ? <p className={styles.panelMessage} role="status">Carregando categorias…</p>
                : loadError ? <p className={styles.panelMessage} role="alert">{loadError}</p>
                    : categories.length === 0 ? <p className={styles.panelMessage}>Nenhuma categoria cadastrada.</p>
                        : <ul className={styles.categoryList}>
                            {categories.map(category => (
                                <li className={styles.categoryRow} key={category.id}>
                                    <div>
                                        <strong>{category.nome}</strong>
                                        <div>{category.ativa ? "Ativa" : "Inativa"}</div>
                                    </div>
                                    <div className={styles.categoryActions}>
                                        <button type="button" className={styles.secondaryButton} disabled={saving}
                                            aria-label={`Editar ${category.nome}`} onClick={() => openEditor(category)}>
                                            Editar
                                        </button>
                                        <button type="button" className={styles.secondaryButton} disabled={saving}
                                            aria-label={`${category.ativa ? "Desativar" : "Reativar"} ${category.nome}`}
                                            onClick={() => changeStatus(category)}>
                                            {category.ativa ? "Desativar" : "Reativar"}
                                        </button>
                                        <button type="button" className={styles.secondaryButton} disabled={saving}
                                            aria-label={`Excluir ${category.nome}`} onClick={() => remove(category)}>
                                            Excluir
                                        </button>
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
                        <input required maxLength={NAME_MAX_LENGTH} value={name} disabled={saving}
                            onChange={event => setName(event.target.value)} />
                    </label>
                    {editorError && <p className={styles.fieldError} role="alert">{editorError}</p>}
                    <div className={styles.categoryActions}>
                        <button type="button" className={styles.secondaryButton} disabled={saving}
                            onClick={() => dialog.current?.close()}>Cancelar</button>
                        <button type="submit" className={styles.primaryButton} disabled={saving || !name.trim()}>
                            {saving ? "Salvando…" : "Salvar"}
                        </button>
                    </div>
                </form>
            </dialog>
        </section>
    );
}
