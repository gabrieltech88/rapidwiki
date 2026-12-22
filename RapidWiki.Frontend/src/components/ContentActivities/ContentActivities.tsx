import { useCallback, useState } from "react";
import { useLocation, useSearchParams } from "react-router";
import { Button } from "@/design-system/Controls";
import { Callout } from "@/design-system/Feedback";
import { SectionNav } from "@/design-system/SectionNav";
import { useMindMapQuery } from "@/hooks/useMindMapQuery";
import { listContentActivities, type ContentActivity } from "@/services/contentActivityService";
import styles from "./ContentActivities.module.css";

const date = new Intl.DateTimeFormat("pt-BR", { dateStyle: "short", timeStyle: "short" });
const labels: Record<ContentActivity["acao"], string> = {
    Criacao: "Criação",
    Edicao: "Edição",
    InicioRevisao: "Início da revisão",
    DescarteRevisao: "Descarte da revisão",
    EnvioAprovacao: "Envio para aprovação",
    Aprovacao: "Aprovação",
    Reprovacao: "Reprovação",
    Publicacao: "Publicação",
    AlteracaoDepartamentos: "Alteração de departamentos",
    AlteracaoVisibilidade: "Alteração de visibilidade",
};
const fields = { titulo: "Título", descricao: "Descrição", conteudo: "Conteúdo" };
const levels = ["Leitor", "Editor", "Gestor", "Administrador"];

function activityDetails(activity: ContentActivity) {
    const data = activity.metadados;
    if (!data) return null;
    if (data.campos?.length) return data.campos.map(field => fields[field]).join(", ");
    if (data.departamentosAdicionados !== null && data.departamentosRemovidos !== null)
        return `Adicionados ${data.departamentosAdicionados} · Removidos ${data.departamentosRemovidos}`;
    if (data.nivelAnterior !== null && data.nivelNovo !== null)
        return `${levels[data.nivelAnterior]} → ${levels[data.nivelNovo]}`;
    if (data.departamentosAprovados !== null) {
        const count = data.departamentosAprovados;
        return `${count} ${count === 1 ? "departamento" : "departamentos"}`;
    }
    return null;
}

export function ContentActivities({ path }: { path: string }) {
    const [pages, setPages] = useState<number[]>([]);
    const before = pages.at(-1);
    const request = useCallback((signal: AbortSignal) => listContentActivities(path, before, signal), [path, before]);
    const { data, loading, error, retry } = useMindMapQuery(request, "Não foi possível carregar as atividades.");
    const next = data?.proximoAntesDe ?? null;

    return <section className={styles.panel} aria-label="Atividades do conteúdo">
        {loading ? <p role="status">Carregando atividades…</p> : error ?
            <Callout tone="danger" title={error} role="alert"><Button onClick={retry}>Tentar novamente</Button></Callout> :
            data?.itens.length ? <ol className={styles.timeline}>{data.itens.map(activity => {
                const detail = activityDetails(activity);
                return <li key={activity.id}>
                    <strong>{activity.metadados?.automatica ? "Aprovação automática" : labels[activity.acao]}</strong>
                    <div className={styles.meta}>
                        {activity.ator} · <time dateTime={activity.ocorridoEm}>{date.format(new Date(activity.ocorridoEm))}</time>
                        {activity.acao === "Publicacao" && activity.numeroPublicacao !== null
                            ? ` · Versão publicada ${activity.numeroPublicacao}`
                            : activity.revisaoId && activity.versao > 0 && ` · Versão do conteúdo ${activity.versao}`}
                    </div>
                    {activity.legado && <div>Registro legado · Acesso baseado nos departamentos no momento da migração</div>}
                    {detail && <div>{detail}</div>}
                </li>;
            })}</ol> : <p>Nenhuma atividade disponível.</p>}
        <div className={styles.navigation}>
            {pages.length > 0 && <Button variant="ghost" onClick={() => setPages(pages.slice(0, -1))}>Página anterior</Button>}
            {next !== null && <Button variant="ghost" onClick={() => setPages([...pages, next])}>Próxima página</Button>}
        </div>
    </section>;
}

export function ContentSectionNav({ label, primary, showVersions = false }: {
    label: string;
    primary: string;
    showVersions?: boolean;
}) {
    const [search] = useSearchParams();
    const { state } = useLocation();
    const tab = search.get("aba");

    function sectionUrl(section?: string) {
        const next = new URLSearchParams(search);
        if (section) next.set("aba", section);
        else next.delete("aba");
        return `?${next}`;
    }

    return <SectionNav label={label} state={state} sections={[
        { to: sectionUrl(), label: primary, current: tab !== "atividades" && (!showVersions || tab !== "versoes") },
        ...(showVersions ? [{ to: sectionUrl("versoes"), label: "Versões", current: tab === "versoes" }] : []),
        { to: sectionUrl("atividades"), label: "Atividades", current: tab === "atividades" },
    ]} />;
}
