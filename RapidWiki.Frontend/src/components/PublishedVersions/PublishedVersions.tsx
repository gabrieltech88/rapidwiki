import { useCallback, useState, type ReactNode } from "react";
import { useSearchParams } from "react-router";
import { ContentActivities, ContentSectionNav } from "@/components/ContentActivities/ContentActivities";
import { Button } from "@/design-system/Controls";
import { Callout } from "@/design-system/Feedback";
import { useMindMapQuery } from "@/hooks/useMindMapQuery";
import { getPublishedVersion, listPublishedVersions, type PublishedVersion, type VersionSummary } from "@/services/publishedVersionService";
import styles from "./PublishedVersions.module.css";

const formatDate = new Intl.DateTimeFormat("pt-BR", { dateStyle: "short", timeStyle: "short" });

function versionMetadata(version: VersionSummary) {
    if (version.legado && version.capturadoEm) {
        return `Versão legada · Capturada em ${formatDate.format(new Date(version.capturadoEm))} · Data e responsável pela publicação desconhecidos`;
    }

    return [version.publicadoEm && formatDate.format(new Date(version.publicadoEm)), version.publicador]
        .filter(Boolean).join(" · ");
}

export function PublishedVersionTabs({ children, path, renderVersion }: {
    children: ReactNode;
    path: string;
    renderVersion: (version: PublishedVersion) => ReactNode;
}) {
    const [search] = useSearchParams();
    const tab = search.get("aba");

    return <>
        <ContentSectionNav label="Visualização do conteúdo" primary="Publicado" showVersions />
        {tab === "atividades" ? <ContentActivities key={path} path={path} /> :
            tab === "versoes" ? <VersionList key={path} path={`${path}/versoes`} renderVersion={renderVersion} /> : children}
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
                    <p>Versão {selected} · {versionMetadata(detail.data.publicacao)} · Somente leitura</p>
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
                    <span>{versionMetadata(item)}</span>
                </li>)}</ul>}
        <div className={styles.navigation}>
            {pages.length > 0 && <Button variant="ghost" onClick={() => setPages(pages.slice(0, -1))}>Página anterior</Button>}
            {items.length === 20 && <Button variant="ghost" onClick={() => setPages([...pages, items[19].numero])}>Próxima página</Button>}
        </div>
    </section>;
}
