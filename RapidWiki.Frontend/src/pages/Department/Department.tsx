import { useEffect, useRef, useState } from "react";
import { useParams, useSearchParams } from "react-router";
import { DepartmentSections } from "@/components/DepartmentSections/DepartmentSections";
import { ProcedureItem } from "@/components/ProcedureItem/ProcedureItem";
import { useTheme } from "@/contexts/ThemeContext";
import { Button, Field, Input } from "@/design-system/Controls";
import { Pagination } from "@/design-system/DataTable";
import { Callout, EmptyState } from "@/design-system/Feedback";
import { listPage, withListPage } from "@/routes/contentNavigation";
import { getDepartmentById } from "@/services/departmentService";
import { getProceduresByDepartment } from "@/services/procedureService";
import styles from "./Department.module.css";

export function Department() {
    const { theme } = useTheme();
    const { departmentId = "" } = useParams();
    const [params, setParams] = useSearchParams();
    const search = params.get("q") ?? "";
    const page = listPage(params);
    const [retry, setRetry] = useState(0);
    const [department, setDepartment] = useState<{
        id: string; data?: Awaited<ReturnType<typeof getDepartmentById>>;
    }>();
    const [result, setResult] = useState<{
        key: string; data?: Awaited<ReturnType<typeof getProceduresByDepartment>>;
    }>();
    const key = JSON.stringify([departmentId, page, search.trim(), retry]);
    const current = result?.key === key ? result : undefined;
    const previousSearch = useRef(search.trim());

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
        const term = search.trim();
        const delay = term === previousSearch.current ? 0 : 400;
        previousSearch.current = term;
        const timer = window.setTimeout(async () => {
            try {
                const data = await getProceduresByDepartment(departmentId, page, term);
                if (active) setResult({ key, data });
            } catch {
                if (active) setResult({ key });
            }
        }, delay);
        return () => { active = false; window.clearTimeout(timer); };
    }, [departmentId, key, page, search]);

    function changeSearch(value: string) {
        const next = withListPage(params, 1);
        if (value) next.set("q", value);
        else next.delete("q");
        setParams(next, { replace: true });
    }

    const data = current?.data;
    const changePage = (value: number) => setParams(withListPage(params, value));
    return (
        <div className={styles.department} data-rw-theme={theme}>
            {department?.id !== departmentId ? <p role="status">Carregando departamento…</p>
                : !department.data ? <Callout tone="danger" role="alert" title="Departamento indisponível." />
                : <>
                    <header><h1>{department.data.name}</h1></header>
                    <DepartmentSections departmentId={departmentId} active="procedures" />
                    <section className={styles.section} aria-labelledby="department-procedures">
                        <div className={styles.toolbar}>
                            <h2 id="department-procedures">Procedimentos</h2>
                            <div role="search" aria-label="Procedimentos do departamento">
                                <Field label="Buscar procedimentos">
                                    {props => <Input {...props} type="search" value={search}
                                        onChange={event => changeSearch(event.target.value)} />}
                                </Field>
                            </div>
                        </div>
                        <p role="status" className={styles.count}>
                            {!current ? "Carregando procedimentos…" : data ? `${data.totalItems} resultado(s)` : ""}
                        </p>
                        {current && (data
                            ? data.items.length ? <div className={styles.list}>
                                {data.items.map(procedure => <ProcedureItem key={procedure.id} procedure={procedure} />)}
                            </div> : <EmptyState title="Nenhum procedimento encontrado"
                                description={search ? "Experimente outro termo ou limpe a busca." : "Os procedimentos publicados aparecem aqui."}
                                action={page > 1 ? <Button onClick={() => changePage(1)}>Voltar à primeira página</Button>
                                    : search ? <Button onClick={() => changeSearch("")}>Limpar busca</Button> : undefined} />
                            : <Callout tone="danger" role="alert" title="Não foi possível carregar os procedimentos.">
                                <Button onClick={() => setRetry(value => value + 1)}>Tentar novamente</Button>
                            </Callout>)}
                        {data && data.totalPages > 1 && page <= data.totalPages &&
                            <Pagination page={page} totalPages={data.totalPages} onChange={changePage} label="Páginas de procedimentos" />}
                    </section>
                </>}
        </div>
    );
}
