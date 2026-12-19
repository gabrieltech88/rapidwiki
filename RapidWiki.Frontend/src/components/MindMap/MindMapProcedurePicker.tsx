import { Select } from "@/design-system/Selectors";
import { ChevronLeft, ChevronRight, FileText, Search, X } from "lucide-react";
import { useCallback, useEffect, useRef, useState, type FormEvent } from "react";

import { useToast } from "@/contexts/ToastContext";
import { useMindMapQuery } from "@/hooks/useMindMapQuery";
import { getDepartments } from "@/services/departmentService";
import { searchPublishedProcedures } from "@/services/procedureService";

import styles from "./MindMapProcedurePicker.module.css";

export function MindMapProcedurePicker({ selectedId, onSelect, onDismiss }: {
    selectedId?: string | null;
    onSelect: (id: string) => void;
    onDismiss: () => void;
}) {
    const dialog = useRef<HTMLDialogElement>(null);
    const notify = useToast();
    const [selected, setSelected] = useState(selectedId);
    const [page, setPage] = useState(1);
    const [term, setTerm] = useState("");
    const [department, setDepartment] = useState("");
    const load = useCallback((signal: AbortSignal) => searchPublishedProcedures(page, term, department, signal),
        [page, term, department]);
    const departments = useMindMapQuery(getDepartments, "Não foi possível consultar os departamentos.");
    const list = useMindMapQuery(load, "Não foi possível consultar os procedimentos.");
    const selectedHere = list.data?.items.find(item => item.id === selected);
    const pages = Math.max(1, Math.ceil((list.data?.totalItems ?? 0) / (list.data?.pageSize ?? 8)));

    useEffect(() => {
        const element = dialog.current;
        element?.showModal();
        return () => element?.close();
    }, []);

    useEffect(() => {
        if (list.error) notify({ type: "error", message: list.error });
        if (departments.error) notify({ type: "error", message: departments.error });
    }, [list.error, departments.error, notify]);

    function search(event: FormEvent<HTMLFormElement>) {
        event.preventDefault();
        setTerm(String(new FormData(event.currentTarget).get("query") ?? "").trim());
        setPage(1);
    }

    return (
        <dialog ref={dialog} className={styles.dialog} aria-labelledby="catalogo-vinculo-titulo" onCancel={event => {
            event.preventDefault();
            onDismiss();
        }}>
            <header className={styles.header}>
                <h2 id="catalogo-vinculo-titulo">Vincular procedimento</h2>
                <button type="button" aria-label="Fechar seleção de procedimento" onClick={onDismiss}><X size={17} /></button>
            </header>
            <form className={styles.search} onSubmit={search}>
                <label>Pesquisar pelo título
                    <input name="query" type="search" maxLength={200} />
                </label>
                <button type="submit"><Search size={16} /> Buscar</button>
            </form>
            <label className={styles.field}>Departamento
                <Select value={department} onValueChange={choice => {
                    setDepartment(choice);
                    setPage(1);
                }}
                    options={[
                        { value: "", label: "Todos os departamentos acessíveis" },
                        ...(departments.data?.map(item => ({ value: item.id, label: item.name })) ?? []),
                    ]} />
            </label>
            {departments.error && <button type="button" onClick={departments.retry}>Recarregar departamentos</button>}
            <div className={styles.results}>
                {list.loading ? <p role="status">Carregando procedimentos…</p>
                    : list.error ? <div role="alert"><p>{list.error}</p><button type="button" onClick={list.retry}>Tentar novamente</button></div>
                        : list.data?.items.length ? <fieldset>
                            <legend>Procedimentos publicados</legend>
                            {list.data.items.map(item => (
                                <label key={item.id} className={styles.result}>
                                    <input type="radio" name="procedure" checked={item.id === selected} onChange={() => setSelected(item.id)} />
                                    <FileText size={16} aria-hidden="true" />
                                    <span>{item.title}</span>
                                </label>
                            ))}
                        </fieldset> : <p>Nenhum procedimento publicado encontrado.</p>}
            </div>
            {list.data && pages > 1 && <nav className={styles.pagination} aria-label="Paginação de procedimentos">
                <button type="button" disabled={page <= 1} aria-label="Página anterior" onClick={() => setPage(page - 1)}><ChevronLeft size={17} /></button>
                <span>Página {page} de {pages}</span>
                <button type="button" disabled={page >= pages} aria-label="Próxima página" onClick={() => setPage(page + 1)}><ChevronRight size={17} /></button>
            </nav>}
            <footer className={styles.footer}>
                <button type="button" onClick={onDismiss}>Cancelar</button>
                <button type="button" className={styles.primary} disabled={!selectedHere}
                    onClick={() => selectedHere && onSelect(selectedHere.id)}>Confirmar vínculo</button>
            </footer>
        </dialog>
    );
}
