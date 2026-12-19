import { PublishedVersionTabs } from "@/components/PublishedVersions/PublishedVersions";
import { ArrowLeft, Pencil } from "lucide-react";
import { useCallback } from "react";
import { useParams, useSearchParams } from "react-router";

import { MindMapExport } from "@/components/MindMap/MindMapExport";
import { MindMapCanvas } from "@/components/MindMap/MindMapCanvas";
import { useTheme } from "@/contexts/ThemeContext";
import { Button, ButtonLink } from "@/design-system/Controls";
import { Badge, Callout } from "@/design-system/Feedback";
import { useAuth } from "@/hooks/useAuth";
import { useMindMapQuery } from "@/hooks/useMindMapQuery";
import { getEditableMindMap, getPublishedMindMap } from "@/services/mindMapService";

import { mindMapBack } from "./mindMapNavigation";
import styles from "./MindMaps.module.css";

export function MindMapView() {
    const { theme } = useTheme();
    const { mindMapId = "" } = useParams();
    const [search] = useSearchParams();
    const { can, hasRole } = useAuth();
    const canTryEdit = can("mapas-mentais.consultar-edicao") && (hasRole("Admin") || hasRole("Editor"));
    const load = useCallback((signal: AbortSignal) => getPublishedMindMap(mindMapId, signal), [mindMapId]);
    const state = useMindMapQuery(load, "Não foi possível abrir o mapa mental.");
    const loadEdit = useCallback((signal: AbortSignal) => canTryEdit && state.data
        ? getEditableMindMap(mindMapId, signal)
        : Promise.resolve(null), [canTryEdit, mindMapId, state.data]);
    const canEdit = Boolean(useMindMapQuery(loadEdit, "Edição indisponível.").data);
    const back = mindMapBack(search);

    return (
        <div className={styles.editorPage} data-rw-theme={theme}>
            <ButtonLink to={back} variant="ghost" className={styles.back}><ArrowLeft size={16} aria-hidden="true" /> Voltar ao catálogo</ButtonLink>
            {state.loading ? <p className={styles.state} role="status">Carregando mapa mental…</p>
                : state.data ? <>
                    <header className={styles.editorHeader}>
                        <div className={styles.editorTitle}>
                            <h1>{state.data.mapa.titulo}</h1>
                            {state.data.mapa.descricao && <p>{state.data.mapa.descricao}</p>}
                            <div className={styles.editorMeta}><Badge tone="success">Publicado</Badge> Somente leitura</div>
                        </div>
                        <div className={styles.editorActions}>
                        <MindMapExport key={mindMapId} id={mindMapId}
                            source={{ versao: state.data.mapa.versaoPublicada }} />
                        {canEdit && <ButtonLink to={`/mind-maps/${mindMapId}/edit${search.size ? `?${search}` : ""}`}>
                            <Pencil size={16} /> Editar mapa
                        </ButtonLink>}
                        </div>
                    </header>
                    <PublishedVersionTabs path={`/mapamental/${mindMapId}/versoes`}
                        renderVersion={version => version.mapa && <MindMapCanvas key={version.publicacao.numero} document={version.mapa} />}>
                        <MindMapCanvas key={mindMapId} document={state.data.conteudo} />
                    </PublishedVersionTabs>
                </> : <Callout tone="danger" role="alert" title={state.error ?? "Não foi possível abrir o mapa mental."}>
                    <Button onClick={state.retry}>Tentar novamente</Button>
                </Callout>}
        </div>
    );
}
