import { useCallback, useState, type ReactNode } from "react";
import { useLocation, useSearchParams } from "react-router";
import { SectionNav } from "@/design-system/SectionNav";
import { Button } from "@/design-system/Controls";
import { Callout } from "@/design-system/Feedback";
import { useMindMapQuery } from "@/hooks/useMindMapQuery";
import { getPublishedVersion, listPublishedVersions, type PublishedVersion } from "@/services/publishedVersionService";
import styles from "./PublishedVersions.module.css";

const formatDate = new Intl.DateTimeFormat("pt-BR", { dateStyle: "short", timeStyle: "short" });

export function PublishedVersionTabs({ children, path, renderVersion }: {
    children: ReactNode;
    path: string;
    renderVersion: (version: PublishedVersion) => ReactNode;
}) {
    const [search] = useSearchParams();
    const { state } = useLocation();
    const showingVersions = search.get("aba") === "versoes";
    function sectionUrl(versions: boolean) {
        const next = new URLSearchParams(search);
        if (versions) next.set("aba", "versoes");
        else next.delete("aba");
        return `?${next}`;
    }

    return <>
        <SectionNav label="Visualização do conteúdo" state={state} sections={[
            { to: sectionUrl(false), label: "Publicado", current: !showingVersions },
            { to: sectionUrl(true), label: "Versões", current: showingVersions },
        ]} />
        {showingVersions ? <VersionList key={path} path={path} renderVersion={renderVersion} /> : children}
    </>;
}

function VersionList({ path, renderVersion }: { path: string; renderVersion: (version: PublishedVersion) => ReactNode }) {
    const [pages, setPages] = useState<number[]>([]);
    const [selected, setSelected] = useState<number>();
    const before = pages.at(-1);
    const listRequest = useCallback((signal: AbortSignal) => listPublishedVersions(path, before, signal), [path, before]);
    const detailRequest = useCallback(async (signal: AbortSignal) => selected === undefined ? null :
        getPublishedVersion(path, selected, signal), [path, selected]);
    const list = useMindMapQuery(listRequest, "Não foi possível carregar as versões.");
    const detail = useMindMapQuery(detailRequest, "Não foi possível abrir a versão.");
    const items = list.data ?? [];

    if (selected !== undefined) {
        return <section className={styles.panel} aria-label="Versão publicada">
            <Button variant="ghost" onClick={() => setSelected(undefined)}>Voltar às versões</Button>
            {detail.loading ? <p role="status">Carregando versão…</p> : detail.error ?
                <Callout tone="danger" role="alert" title={detail.error}><Button onClick={detail.retry}>Tentar novamente</Button></Callout> :
                detail.data && <>
                    <h2>{detail.data.titulo}</h2>
                    {detail.data.descricao && <p>{detail.data.descricao}</p>}
                    <p>Versão {selected} · {formatDate.format(new Date(detail.data.publicacao.publicadoEm))}
                        {" · "}{detail.data.publicacao.publicador} · Somente leitura</p>
                    {renderVersion(detail.data)}
                </>}
        </section>;
    }

    return <section className={styles.panel} aria-label="Versões publicadas">
        {list.loading ? <p role="status">Carregando versões…</p> : list.error ?
            <Callout tone="danger" role="alert" title={list.error}><Button onClick={list.retry}>Tentar novamente</Button></Callout> :
            items.length === 0 ? <p>Nenhuma versão nesta página.</p> :
                <ul className={styles.list}>{items.map(item => <li key={item.numero}>
                    <Button variant="ghost" onClick={() => setSelected(item.numero)}>Versão {item.numero}</Button>
                    <span>{formatDate.format(new Date(item.publicadoEm))} · {item.publicador}</span>
                </li>)}</ul>}
        <div className={styles.navigation}>
            {pages.length > 0 && <Button variant="ghost" onClick={() => setPages(pages.slice(0, -1))}>Página anterior</Button>}
            {items.length === 20 && <Button variant="ghost" onClick={() => setPages([...pages, items[19].numero])}>Próxima página</Button>}
        </div>
    </section>;
}
