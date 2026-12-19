import { Select } from "@/design-system/Selectors";
import { ArrowDown, ArrowDownToLine, ArrowUp, ArrowUpToLine, Copy, X } from "lucide-react";
import { shapeNames, stickyColors } from "@/lib/mind-map-document";
import type { MindMapAppearance, MindMapConnection, MindMapNode } from "@/types/MindMap";
import styles from "./MindMapCanvas.module.css";

const lines = { continua: "Contínua", tracejada: "Tracejada", pontilhada: "Pontilhada" } as const;
const routes = {
    reto: ["Reta", "M2 12L22 4"], curvo: ["Curva", "M2 12C12 12 12 4 22 4"],
    suave: ["Suave", "M2 13H8Q12 13 12 9V7Q12 3 16 3H22"], ortogonal: ["Ortogonal", "M2 13H12V3H22"],
} as const;
function Choice<T extends string>({ label, value, options, onChange }: {
    label: string; value: T; options: Record<T, string>; onChange: (value: T) => void;
}) {
    return <label>{label}<Select value={value} onValueChange={choice => onChange(choice as T)}
        options={[
            ...Object.entries(options).map(([key, name]) => ({ value: key, label: String(name) })),
        ]} /></label>;
}
function Measure({ label, value, min, max, step = 1, onChange }: {
    label: string; value: number; min: number; max: number; step?: number; onChange: (value: number) => void;
}) {
    return <label>{label}<input type="number" key={value} min={min} max={max} step={step} defaultValue={value}
        onBlur={event => {
            if (event.target.value === "") { event.target.value = String(value); return; }
            const result = Math.max(min, Math.min(max, event.target.valueAsNumber));
            if (Number.isFinite(result)) { event.target.value = String(result); onChange(result); }
        }} onKeyDown={event => { if (event.key === "Enter") event.currentTarget.blur(); }} /></label>;
}

export function NodeProperties({ node, update }: { node: MindMapNode; update: (patch: Partial<MindMapNode>) => void }) {
    const appearance = node.aparencia ?? {};
    const change = (patch: Partial<MindMapAppearance>) => update({ aparencia: { ...appearance, ...patch } });
    const restricted = node.estilo === "quadrado" || node.estilo === "circulo";
    return <>
        {node.tipo !== "texto" && <Choice label="Forma" value={node.estilo ?? "arredondado"} options={shapeNames} onChange={estilo =>
            update({ estilo, ...(estilo === "quadrado" || estilo === "circulo" ? { altura: node.largura } : {}) })} />}
        <Choice label="Alinhamento" value={appearance.alinhamento ?? "centro"}
            options={{ esquerda: "Esquerda", centro: "Centro", direita: "Direita" }} onChange={alinhamento => change({ alinhamento })} />
        <div className={styles.propertyTools} role="group" aria-label="Formatação do texto">
            {([["negrito", "Negrito", "N"], ["italico", "Itálico", "I"], ["sublinhado", "Sublinhado", "S"]] as const).map(([field, name, text]) =>
                <button type="button" className={styles.iconButton} key={field} title={name} aria-label={name}
                    aria-pressed={appearance[field] ?? false} onClick={() => change({ [field]: !appearance[field] })}>{text}</button>)}
        </div>
        {node.tipo === "nota" && <div className={styles.propertyTools} role="group" aria-label="Cores da nota">
            {Object.entries(stickyColors).map(([label, color]) =>
                <button key={label} type="button" className={styles.swatch} title={label} aria-label={label}
                    style={{ backgroundColor: color }} aria-pressed={node.corFundo === color}
                    onClick={() => update({ corFundo: color, corTexto: "#172554" })} />)}
        </div>}
        <details className={styles.fineProperties}>
            <summary>Dimensões e acabamento</summary>
            <div className={styles.measurements}>
                <Measure label="Largura" value={node.largura} min={16} max={4096}
                    onChange={largura => update({ largura, ...(restricted ? { altura: largura } : {}) })} />
                {!restricted && <Measure label="Altura" value={node.altura} min={16} max={4096} onChange={altura => update({ altura })} />}
                <Measure label="Fonte" value={appearance.fonte ?? 15} min={8} max={96} onChange={fonte => change({ fonte })} />
                <Measure label="Opacidade (%)" value={Math.round((appearance.opacidade ?? 1) * 100)} min={0} max={100}
                    onChange={value => change({ opacidade: value / 100 })} />
            </div>
            {node.tipo !== "texto" && <>
                <Measure label="Espessura da borda" value={appearance.espessuraBorda ?? 1.5} min={0} max={12} step={0.5}
                    onChange={espessuraBorda => change({ espessuraBorda })} />
                <Choice label="Estilo da borda" value={appearance.linhaBorda ?? "continua"} options={lines} onChange={linhaBorda => change({ linhaBorda })} />
            </>}
        </details>
    </>;
}

export function CanvasOrderActions({ duplicate, order }: {
    duplicate: () => void; order: (action: "subir" | "descer" | "frente" | "fundo") => void;
}) {
    return <div className={styles.propertyTools} role="group" aria-label="Ordem e cópia">
        {([["subir", "Enviar para frente", ArrowUp], ["descer", "Enviar para trás", ArrowDown],
            ["frente", "Trazer para a frente", ArrowUpToLine], ["fundo", "Enviar para o fundo", ArrowDownToLine]] as const)
            .map(([action, label, Icon]) => <button key={action} className={styles.iconButton} type="button"
                aria-label={label} title={label} onClick={() => order(action)}><Icon size={15} /></button>)}
        <button type="button" className={styles.iconButton} aria-label="Duplicar seleção" title="Duplicar seleção" onClick={duplicate}><Copy size={15} /></button>
    </div>;
}

export function EdgeProperties({ edge, update, close, detach, endGroup, onLease }: {
    edge: MindMapConnection; update?: (patch: Partial<MindMapConnection>, group?: string) => void; close: () => void;
    detach: (side: "origem" | "destino") => void; endGroup: (group: string) => void; onLease: (active: boolean) => void;
}) {
    return <aside className={styles.inspector} aria-label="Propriedades da linha">
        <div className={styles.inspectorHeader}>
            <h2>{edge.tipo === "ramificacao" ? "Ramificação hierárquica" : "Linha ou conexão"}</h2>
            <button type="button" className={styles.iconButton} aria-label="Fechar propriedades" onClick={close}><X size={15} /></button>
        </div>
        {update ? <>
            <div className={styles.propertyTools} role="group" aria-label="Trajeto da conexão">
                {(Object.keys(routes) as (keyof typeof routes)[]).map(trajeto => {
                    const [label, path] = routes[trajeto];
                    return <button className={styles.iconButton} key={trajeto} type="button" aria-pressed={(edge.trajeto ?? "curvo") === trajeto}
                        aria-label={label} title={label} onClick={() => update({ trajeto })}>
                        <svg viewBox="0 0 24 16" width="22" height="16" fill="none" aria-hidden="true">
                            <path d={path} stroke="currentColor" strokeWidth="1.7" strokeLinecap="round" />
                        </svg>
                    </button>;
                })}
                {edge.pontoTrajeto && <button type="button" className={styles.textButton} onClick={() => update({ pontoTrajeto: null })}>
                    Restaurar trajeto
                </button>}
            </div>
            <Choice label="Estilo" value={edge.linha ?? (edge.tipo === "ramificacao" ? "continua" : "tracejada")}
                options={lines} onChange={linha => update({ linha })} />
            <label>Rótulo<input value={edge.rotulo ?? ""} maxLength={120}
                onFocus={() => onLease(true)} onBlur={() => { endGroup(`${edge.id}:rotulo`); onLease(false); }} onChange={event => update({ rotulo: event.target.value || null }, `${edge.id}:rotulo`)} /></label>
            <label>Cor<input type="color" value={edge.cor ?? "#2563eb"} onBlur={() => endGroup(`${edge.id}:cor`)}
                onChange={event => update({ cor: event.target.value }, `${edge.id}:cor`)} /></label>
            <div className={styles.measurements}>
                <Measure label="Espessura" value={edge.espessura ?? 2} min={1} max={12} step={0.5} onChange={espessura => update({ espessura })} />
                <Measure label="Opacidade (%)" value={Math.round((edge.opacidade ?? 1) * 100)} min={0} max={100}
                    onChange={value => update({ opacidade: value / 100 })} />
            </div>
            <div className={styles.propertyTools}>
                <label><input type="checkbox" checked={edge.setaInicial ?? (edge.marcador === "setaDupla")}
                    onChange={event => update({ setaInicial: event.target.checked })} /> Seta de origem</label>
                <label><input type="checkbox" checked={edge.setaFinal ?? (edge.marcador === "seta" || edge.marcador === "setaDupla")}
                    onChange={event => update({ setaFinal: event.target.checked })} /> Seta de destino</label>
            </div>
            {edge.tipo !== "ramificacao" && <div className={styles.propertyTools}>
                <button type="button" className={styles.textButton} onClick={() => update({
                    origemId: edge.destinoId, destinoId: edge.origemId,
                    origemLivre: edge.destinoLivre, destinoLivre: edge.origemLivre,
                    pontoOrigem: edge.pontoDestino, pontoDestino: edge.pontoOrigem,
                })}>Inverter direção</button>
                {edge.origemId && <button type="button" className={styles.textButton} onClick={() => detach("origem")}>Soltar origem</button>}
                {edge.destinoId && <button type="button" className={styles.textButton} onClick={() => detach("destino")}>Soltar destino</button>}
            </div>}
        </> : edge.rotulo && <p className={styles.inspectorText}>{edge.rotulo}</p>}
    </aside>;
}
