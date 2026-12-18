import { useState } from "react";
import type { OpcaoAviso, OpcoesAviso, PublicoAviso } from "@/types/Aviso";
import { fontesDestinatario } from "./fontesDestinatario";
import styles from "./Avisos.module.css";
import { Checkbox, Field, Input } from "@/design-system/Controls";
import { Pagination } from "@/design-system/DataTable";
import { Badge, EmptyState } from "@/design-system/Feedback";

function marcar(ids: string[], id: string, checked: boolean) {
    return checked ? [...ids.filter(item => item !== id), id] : ids.filter(item => item !== id);
}

function GrupoPublico({ label, opcoes, ids, onChange }: {
    label: string;
    opcoes: OpcaoAviso[];
    ids: string[];
    onChange: (ids: string[]) => void;
}) {
    return (
        <fieldset className={styles.group}>
            <legend>{label} ({ids.length})</legend>
            {opcoes.length ? <div className={styles.options}>
                {opcoes.map(item => <Checkbox key={item.id} checked={ids.includes(item.id)}
                    onChange={event => onChange(marcar(ids, item.id, event.target.checked))}>{item.nome}</Checkbox>)}
            </div> : <p className={styles.hint}>Nenhuma opção disponível.</p>}
        </fieldset>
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
        <fieldset className={styles.section}>
            <legend>Público</legend>
            {admin && <Checkbox checked={publico.geral} onChange={event => onChange({ ...publico, geral: event.target.checked })}>
                Aviso geral
            </Checkbox>}
            {publico.geral ? <p>Todas as contas ativas no momento da publicação.</p> : <>
                <div className={styles.columns}>
                    <GrupoPublico label="Departamentos" opcoes={opcoes.departamentos} ids={publico.departamentos}
                        onChange={departamentos => onChange({ ...publico, departamentos })} />
                    <GrupoPublico label="Cargos" opcoes={opcoes.cargos} ids={publico.cargos}
                        onChange={cargos => onChange({ ...publico, cargos })} />
                </div>
                <p className={styles.hint}>Quem corresponde aos filtros já aparece selecionado. Marque ou desmarque pessoas para ajustar o público.</p>
                <Field label="Buscar pessoas">
                    {props => <Input {...props} type="search" value={busca}
                        onChange={event => { setBusca(event.target.value); setPagina(1); }} />}
                </Field>
                <Checkbox checked={somenteSelecionados} onChange={event => { setSomenteSelecionados(event.target.checked); setPagina(1); }}>
                    Mostrar apenas selecionados
                </Checkbox>
                <p role="status">{selecionados.size} destinatários selecionados</p>
                {visiveis.length === 0 && <EmptyState title="Nenhuma pessoa encontrada" description="Ajuste a busca ou confira os grupos selecionados." />}
                <ul className={styles.people}>
                    {visiveis.map(pessoa => {
                        const selecionado = selecionados.has(pessoa.id);
                        const fontes = fontesDestinatario(selecionado, filtrados.has(pessoa.id), publico.incluidos.includes(pessoa.id));
                        return (
                            <li key={pessoa.id}>
                                <Checkbox checked={selecionado} onChange={event => alternar(pessoa.id, event.target.checked)}>
                                    {pessoa.nome}
                                    <span className={styles.hint}>
                                        {opcoes.departamentos.filter(dep => pessoa.departamentos.includes(dep.id)).map(dep => dep.nome).join(", ")}
                                    </span>
                                    {(fontes.porFiltros || fontes.manual) && <span className={styles.badges}>
                                        {fontes.porFiltros && <Badge tone="info">Inclusão por filtros</Badge>}
                                        {fontes.manual && <Badge tone="success">Inclusão manual</Badge>}
                                    </span>}
                                </Checkbox>
                            </li>
                        );
                    })}
                </ul>
                {pessoas.length > porPagina && <Pagination page={atual} totalPages={Math.ceil(pessoas.length / porPagina)}
                    label="Páginas de pessoas" onChange={setPagina} />}
            </>}
        </fieldset>
    );
}
