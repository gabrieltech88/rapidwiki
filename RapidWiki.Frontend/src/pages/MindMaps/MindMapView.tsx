import { ArrowLeft, Pencil } from "lucide-react";
import { useCallback } from "react";
import { Link, useParams, useSearchParams } from "react-router";

import { MindMapExport } from "@/components/MindMap/MindMapExport";
import { MindMapCanvas } from "@/components/MindMap/MindMapCanvas";
import { useAuth } from "@/hooks/useAuth";
import { useMindMapQuery } from "@/hooks/useMindMapQuery";
import { getEditableMindMap, getPublishedMindMap } from "@/services/mindMapService";

import { mindMapBack } from "./mindMapNavigation";
import styles from "./MindMaps.module.css";

export function MindMapView() {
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
        <div className={styles.editorPage}>
            <Link to={back} className={styles.back}><ArrowLeft size={16} /> Voltar</Link>
            {state.loading ? <p className={styles.state} role="status">Carregando mapa mental…</p>
                : state.data ? <>
                    <header className={styles.editorHeader}>
                        <div className={styles.editorTitle}>
                            <h1>{state.data.mapa.titulo}</h1>
                            {state.data.mapa.descricao && <p>{state.data.mapa.descricao}</p>}
                            <div className={styles.editorMeta}><span className={styles.badge}>Publicado</span> Somente leitura</div>
                        </div>
                        <div className={styles.editorActions}>
                        <MindMapExport key={mindMapId} id={mindMapId} buttonClass={styles.button}
                            source={{ versao: state.data.mapa.versaoPublicada }} />
                        {canEdit && <Link className={styles.button} to={`/mind-maps/${mindMapId}/edit${search.size ? `?${search}` : ""}`}>
                            <Pencil size={16} /> Editar mapa
                        </Link>}
                        </div>
                    </header>
                    <MindMapCanvas key={mindMapId} document={state.data.conteudo} />
                </> : <div className={styles.state} role="alert">
                    <p>{state.error}</p>
                    <button className={styles.button} onClick={state.retry}>Tentar novamente</button>
                </div>}
        </div>
    );
}
