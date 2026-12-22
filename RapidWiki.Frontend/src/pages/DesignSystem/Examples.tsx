import { ArrowDown, ArrowUp, FileText, Save, Search } from "lucide-react";
import { useEffect, useRef, useState, type FormEvent } from "react";
import { Button, Checkbox, Field, Input, Textarea } from "@/design-system/Controls";
import { Combobox, MultiSelect, Select } from "@/design-system/Selectors";
import { DataTable, Pagination } from "@/design-system/DataTable";
import { Badge, Callout, EmptyState } from "@/design-system/Feedback";
import styles from "./DesignSystemDemo.module.scss";

export function FormExample() {
    const form = useRef<HTMLFormElement>(null);
    const [errors, setErrors] = useState<{ title?: string; email?: string }>({});
    const [saving, setSaving] = useState(false);
    const [saved, setSaved] = useState(false);
    const [departments, setDepartments] = useState<string[]>([]);
    const [reviewer, setReviewer] = useState("");

    useEffect(() => {
        if (!saving) return;
        const timer = window.setTimeout(() => {
            setSaving(false);
            setSaved(true);
        }, 850);
        return () => window.clearTimeout(timer);
    }, [saving]);

    function submit(event: FormEvent<HTMLFormElement>) {
        event.preventDefault();
        if (saving) return;

        const data = new FormData(event.currentTarget);
        const email = event.currentTarget.elements.namedItem("email");
        const nextErrors = {
            title: String(data.get("title") ?? "").trim() ? undefined : "Informe um título.",
            email: email instanceof HTMLInputElement && !email.validity.valid ? "Informe um e-mail válido." : undefined,
        };
        setErrors(nextErrors);
        if (nextErrors.title || nextErrors.email) {
            const name = nextErrors.title ? "title" : "email";
            requestAnimationFrame(() => {
                const field = form.current?.elements.namedItem(name);
                if (field instanceof HTMLInputElement) field.focus();
            });
            return;
        }
        setSaved(false);
        setSaving(true);
    }

    return (
        <form className={styles.panel} ref={form} noValidate onSubmit={submit}
            onChange={() => { setSaving(false); setSaved(false); }}
            onReset={() => { setErrors({}); setSaved(false); setDepartments([]); setReviewer(""); }}
            aria-label="Formulário de exemplo">
            <div className={styles.fields}>
                <Field id="exemplo-titulo" label="Título" required error={errors.title}>
                    {props => <Input {...props} name="title" placeholder="Ex. Guia de instalação" maxLength={120}
                        onChange={() => setErrors(current => ({ ...current, title: undefined }))} />}
                </Field>
                <Field label="E-mail para revisão" hint="Use um endereço de exemplo." required error={errors.email}>
                    {props => <Input {...props} name="email" type="email" placeholder="equipe@example.com" autoComplete="off"
                        onChange={() => setErrors(current => ({ ...current, email: undefined }))} />}
                </Field>
                <Field label="Categoria">
                    {props => <Select {...props} name="category" defaultValue="procedimento"
                        options={[
                            { label: "Conhecimento", items: [
                                { value: "procedimento", label: "Procedimento", icon: <FileText size={16} />, description: "Instruções de trabalho" },
                                { value: "referencia", label: "Referência" },
                            ] },
                            { value: "comunicado", label: "Comunicado" },
                        ]} />}
                </Field>
                <Field label="Origem do registro">
                    {props => <Input {...props} value="Demonstração local" readOnly />}
                </Field>
                <Field label="Departamentos">
                    {props => <MultiSelect {...props} name="departments" value={departments} onValueChange={setDepartments}
                        options={[{ value: "suporte", label: "Suporte" }, { value: "estoque", label: "Estoque" }]} />}
                </Field>
                <Field label="Pessoa revisora">
                    {props => <Combobox {...props} name="reviewer" value={reviewer} onValueChange={setReviewer}
                        placeholder="Busque pelo nome"
                        options={[{ value: "ana", label: "Ana Lima" }, { value: "caio", label: "Caio Nunes" }]} />}
                </Field>
                <div className={styles.fullRow}>
                    <Field label="Resumo">
                        {props => <Textarea {...props} name="summary" placeholder="Descreva o conteúdo em uma frase." maxLength={240} />}
                    </Field>
                </div>
            </div>
            <Checkbox name="notify">Notificar a equipe revisora</Checkbox>
            <div className={styles.formActions}>
                <Button type="submit" variant="primary" loading={saving}>
                    {!saving && <Save size={16} aria-hidden="true" />}
                    {saving ? "Salvando…" : "Salvar exemplo"}
                </Button>
                <Button type="reset" variant="ghost" disabled={saving}>Limpar campos</Button>
            </div>
            <div className={styles.formStatus} role="status">
                {saved && <Callout title="Exemplo salvo." tone="success">A simulação foi concluída nesta página.</Callout>}
                {(errors.title || errors.email) && <span className={styles.validationMessage}>Revise os campos destacados.</span>}
            </div>
        </form>
    );
}

const status = {
    published: "Publicado",
    review: "Em revisão",
    draft: "Rascunho",
} as const;
type Status = keyof typeof status;

const tone = { published: "success", review: "warning", draft: "neutral" } as const;

const documents: { title: string; status: Status; updated: string }[] = [
    { title: "Guia de instalação", status: "published", updated: "2026-12-17" },
    { title: "Checklist de atendimento", status: "review", updated: "2026-12-15" },
    { title: "Padrão de documentação", status: "draft", updated: "2026-12-12" },
    { title: "Acesso ao portal interno", status: "published", updated: "2026-12-08" },
    { title: "Validação de equipamento", status: "review", updated: "2026-12-05" },
    { title: "Protocolo de comunicação", status: "draft", updated: "2026-12-02" },
];

const pageSize = 3;
const dateFormat = new Intl.DateTimeFormat("pt-BR", { dateStyle: "medium", timeZone: "UTC" });
const collator = new Intl.Collator("pt-BR");
const normalize = (value: string) => value.normalize("NFD").replace(/\p{Mark}/gu, "").toLowerCase();
type Column = "title" | "updated";

export function TableExample() {
    const search = useRef<HTMLInputElement>(null);
    const [query, setQuery] = useState("");
    const [filter, setFilter] = useState("");
    const [page, setPage] = useState(1);
    const [sort, setSort] = useState<{ column: Column; ascending: boolean }>({ column: "updated", ascending: false });
    const term = normalize(query.trim());
    const filtered = documents
        .filter(row => (!filter || row.status === filter) && normalize(row.title).includes(term))
        .sort((a, b) => (sort.ascending ? 1 : -1) * collator.compare(a[sort.column], b[sort.column]));
    const totalPages = Math.ceil(filtered.length / pageSize);
    const pageRows = filtered.slice((page - 1) * pageSize, page * pageSize);

    function clear() {
        setQuery("");
        setFilter("");
        setPage(1);
        search.current?.focus();
    }

    function sortBy(column: Column) {
        setSort(current => ({ column, ascending: column !== current.column || !current.ascending }));
        setPage(1);
    }

    function columnHeader(column: Column, label: string) {
        const order = sort.column === column ? (sort.ascending ? "ascending" : "descending") : undefined;
        const Icon = order === "ascending" ? ArrowUp : ArrowDown;
        return (
            <th scope="col" aria-sort={order}>
                <button type="button" className={styles.sort} onClick={() => sortBy(column)}>
                    {label}
                    {order && <Icon size={14} aria-hidden="true" />}
                </button>
            </th>
        );
    }

    return (
        <div className={styles.panel}>
            <div className={styles.tableTools}>
                <div className={styles.search}>
                    <Search aria-hidden="true" size={17} />
                    <Input id="busca-exemplos" ref={search} aria-label="Buscar documentos" type="search"
                        placeholder="Buscar documentos" value={query}
                        onChange={event => { setQuery(event.target.value); setPage(1); }} />
                </div>
                <Select value={filter} aria-label="Filtrar por situação"
                    onValueChange={choice => { setFilter(choice); setPage(1); }}
                    options={[
                        { value: "", label: "Todas as situações" },
                        ...Object.entries(status).map(([key, value]) => ({ value: key, label: value })),
                    ]} />
            </div>
            <p className={styles.results} role="status">
                {filtered.length} {filtered.length === 1 ? "documento" : "documentos"}
            </p>
            {pageRows.length === 0 ? (
                <EmptyState title="Nenhum documento encontrado" description="Tente outro termo ou remova os filtros."
                    action={<Button onClick={clear}>Limpar filtros</Button>} />
            ) : (
                <>
                    <DataTable caption="Documentos de exemplo">
                        <thead>
                            <tr>
                                {columnHeader("title", "Documento")}
                                <th scope="col">Situação</th>
                                {columnHeader("updated", "Última atualização")}
                            </tr>
                        </thead>
                        <tbody>
                            {pageRows.map(row => (
                                <tr key={row.title}>
                                    <th scope="row">{row.title}</th>
                                    <td><Badge tone={tone[row.status]}>{status[row.status]}</Badge></td>
                                    <td><time dateTime={row.updated}>{dateFormat.format(new Date(row.updated))}</time></td>
                                </tr>
                            ))}
                        </tbody>
                    </DataTable>
                    {totalPages > 1 && <div className={styles.pagination}>
                        <Pagination page={page} totalPages={totalPages} onChange={setPage} label="Páginas de documentos" />
                    </div>}
                </>
            )}
        </div>
    );
}
