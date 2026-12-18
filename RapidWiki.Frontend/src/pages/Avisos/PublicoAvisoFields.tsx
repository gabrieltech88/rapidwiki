import { useId, useState } from "react";
import type { OpcaoAviso, OpcoesAviso, PublicoAviso } from "@/types/Aviso";
import styles from "./Avisos.module.css";
import shared from "@/pages/Gmud/Gmud.module.css";

function marcar(ids: string[], id: string, checked: boolean) {
    return checked ? [...ids.filter(item => item !== id), id] : ids.filter(item => item !== id);
}

function GrupoPublico({ label, opcoes, ids, onChange }: {
    label: string;
    opcoes: OpcaoAviso[];
    ids: string[];
    onChange: (ids: string[]) => void;
}) {
    const inputId = useId();
    return (
        <div className={shared.field}>
            <label htmlFor={inputId}>{label}</label>
            <select id={inputId} multiple size={Math.min(6, Math.max(2, opcoes.length))}
                value={ids} onChange={event => onChange(Array.from(event.currentTarget.selectedOptions, item => item.value))}>
                {opcoes.map(item => <option key={item.id} value={item.id}>{item.nome}</option>)}
            </select>
        </div>
    );
}

export function PublicoAvisoFields({ publico, opcoes, admin, onChange }: {
    publico: PublicoAviso;
    opcoes: OpcoesAviso;
    admin: boolean;
    onChange: (publico: PublicoAviso) => void;
}) {
    const [busca, setBusca] = useState("");
    const [somenteSelecionados, setSomenteSelecionados] = useState(false);
    const [pagina, setPagina] = useState(1);
    const filtrados = new Set(opcoes.pessoas.filter(pessoa =>
        (publico.departamentos.length > 0 || publico.cargos.length > 0) &&
        (!publico.departamentos.length || pessoa.departamentos.some(id => publico.departamentos.includes(id))) &&
        (!publico.cargos.length || pessoa.cargos.some(id => publico.cargos.includes(id))),
    ).map(pessoa => pessoa.id));
    const selecionados = new Set(opcoes.pessoas.filter(pessoa =>
        (filtrados.has(pessoa.id) || publico.incluidos.includes(pessoa.id)) &&
        !publico.excluidos.includes(pessoa.id),
    ).map(pessoa => pessoa.id));
    const normalizar = (texto: string) => texto.normalize("NFD").replace(/\p{Diacritic}/gu, "").toLocaleLowerCase("pt-BR");
    const pessoas = opcoes.pessoas.filter(pessoa => (!somenteSelecionados || selecionados.has(pessoa.id)) &&
        normalizar(pessoa.nome).includes(normalizar(busca.trim())));
    const porPagina = 20;
    const atual = Math.min(pagina, Math.max(1, Math.ceil(pessoas.length / porPagina)));
    const visiveis = pessoas.slice((atual - 1) * porPagina, atual * porPagina);

    function alternar(id: string, checked: boolean) {
        onChange({
            ...publico,
            incluidos: marcar(publico.incluidos, id, checked && !filtrados.has(id)),
            excluidos: marcar(publico.excluidos, id, !checked),
        });
    }

    return (
        <fieldset className={shared.section}>
            <legend>Público</legend>
            {admin && <label className={styles.check}>
                <input type="checkbox" checked={publico.geral}
                    onChange={event => onChange({ ...publico, geral: event.target.checked })} />
                Aviso geral
            </label>}
            {publico.geral ? <p>Todas as contas ativas no momento da publicação.</p> : <>
                <div className={styles.columns}>
                    <GrupoPublico label="Departamentos" opcoes={opcoes.departamentos} ids={publico.departamentos}
                        onChange={departamentos => onChange({ ...publico, departamentos })} />
                    <GrupoPublico label="Cargos" opcoes={opcoes.cargos} ids={publico.cargos}
                        onChange={cargos => onChange({ ...publico, cargos })} />
                </div>
                <p className={shared.sectionHint}>Quem corresponde aos filtros já aparece selecionado. Marque ou desmarque pessoas para ajustar o público.</p>
                <div className={shared.field}>
                    <label htmlFor="busca-destinatarios">Buscar pessoas</label>
                    <input id="busca-destinatarios" type="search" value={busca}
                        onChange={event => { setBusca(event.target.value); setPagina(1); }} />
                </div>
                <label className={styles.check}>
                    <input type="checkbox" checked={somenteSelecionados}
                        onChange={event => { setSomenteSelecionados(event.target.checked); setPagina(1); }} />
                    Mostrar apenas selecionados
                </label>
                <p role="status">{selecionados.size} destinatários selecionados</p>
                {visiveis.length === 0 && <p>Nenhuma pessoa encontrada.</p>}
                <ul className={styles.people}>
                    {visiveis.map(pessoa => (
                        <li key={pessoa.id}>
                            <label className={styles.check}>
                                <input type="checkbox" checked={selecionados.has(pessoa.id)}
                                    onChange={event => alternar(pessoa.id, event.target.checked)} />
                                {pessoa.nome}
                                <span className={shared.sectionHint}>
                                    {opcoes.departamentos.filter(dep => pessoa.departamentos.includes(dep.id)).map(dep => dep.nome).join(", ")}
                                </span>
                            </label>
                        </li>
                    ))}
                </ul>
                {pessoas.length > porPagina && <div className={shared.actions}>
                    <button type="button" className={shared.button} disabled={atual === 1} onClick={() => setPagina(atual - 1)}>Anterior</button>
                    <span>Página {atual}</span>
                    <button type="button" className={shared.button} disabled={atual * porPagina >= pessoas.length}
                        onClick={() => setPagina(atual + 1)}>Próxima</button>
                </div>}
            </>}
        </fieldset>
    );
}
