import { Select } from "@/design-system/Selectors";
import { useEffect, useRef, useState } from "react";
import { Button, Field, Input, SearchInput } from "@/design-system/Controls";
import { Callout } from "@/design-system/Feedback";
import { useAuth } from "@/hooks/useAuth";
import { getGmud, getGmuds } from "@/services/gmudService";
import { getProcedureById, searchPublishedProcedures } from "@/services/procedureService";
import type { RecursoAviso } from "@/types/Aviso";
import styles from "./Avisos.module.css";

type Resultado = { id: string; title: string };

export function RecursoAvisoFields({ tipo, value, idInicial, onChange }: {
    tipo: RecursoAviso;
    value: string;
    idInicial?: string;
    onChange: (value: string) => void;
}) {
    const campo = useRef<HTMLInputElement>(null);
    const { can } = useAuth();
    const podeBuscar = can(tipo === "Gmud" ? "gmuds.listar" : "procedimentos.listar");
    const podeConsultar = can(tipo === "Gmud" ? "gmuds.consultar" : "procedimentos.consultar");
    const [recursoInicial, setRecursoInicial] = useState<Resultado>();
    const [consulta, setConsulta] = useState<{ termo: string }>();
    const [resposta, setResposta] = useState<{ consulta: { termo: string }; itens?: Resultado[]; mais?: boolean }>();
    const [selecionado, setSelecionado] = useState<Resultado>();
    const atual = resposta?.consulta === consulta ? resposta : undefined;
    const itens = atual?.itens;

    useEffect(() => {
        if (!idInicial || !podeConsultar) return;
        const controller = new AbortController();
        const consulta = tipo === "Gmud"
            ? getGmud(idInicial, controller.signal).then(item => item.titulo)
            : getProcedureById(idInicial, controller.signal).then(item => item.title);
        void consulta.then(title => {
            if (!controller.signal.aborted) setRecursoInicial({ id: idInicial, title });
        }).catch(() => {
            // O identificador continua disponível se a consulta falhar.
        });
        return () => controller.abort();
    }, [idInicial, podeConsultar, tipo]);

    const tituloSelecionado = selecionado?.id === value ? selecionado.title
        : podeConsultar && recursoInicial?.id === value ? recursoInicial.title : undefined;

    useEffect(() => {
        if (!consulta || !podeBuscar) return;
        const controller = new AbortController();
        const buscar = async () => {
            if (tipo === "Gmud") {
                const { items, totalPages } = await getGmuds({ page: 1, search: consulta.termo }, controller.signal);
                return { itens: items.map(item => ({ id: item.id, title: [item.codigo, item.titulo].filter(Boolean).join(" · ") })), mais: totalPages > 1 };
            }
            const { items, totalItems, pageSize } = await searchPublishedProcedures(1, consulta.termo, "", controller.signal);
            return { itens: items, mais: totalItems > pageSize };
        };
        void buscar().then(resultado => {
            if (!controller.signal.aborted) setResposta({ consulta, ...resultado });
        }).catch(() => {
            if (!controller.signal.aborted) setResposta({ consulta });
        });
        return () => controller.abort();
    }, [consulta, podeBuscar, tipo]);

    function buscar() {
        const termo = campo.current?.value.trim();
        if (termo) setConsulta({ termo });
    }

    return <div className={styles.stack}>
        {podeBuscar && <>
            <Field id="aviso-busca-recurso" label={tipo === "Gmud" ? "Buscar GMUD por código ou título" : "Buscar procedimento publicado"}>
                {props => <div className={styles.actions}>
                    <SearchInput {...props} ref={campo} maxLength={200} onKeyDown={event => {
                        if (event.key === "Enter") { event.preventDefault(); buscar(); }
                    }} />
                    <Button onClick={() => buscar()}>Buscar recurso</Button>
                </div>}
            </Field>
            {consulta && (!atual ? <p role="status">Buscando recursos…</p> : !itens
                ? <Callout tone="danger" role="alert" title="Não foi possível buscar os recursos.">
                    <Button onClick={() => setConsulta({ ...consulta })}>Tentar novamente</Button>
                </Callout>
                : <div>
                    <p role="status">{itens.length ? "Selecione um recurso nos resultados." : "Nenhum recurso encontrado."}
                        {atual.mais && " Refine a busca para encontrar outros resultados."}</p>
                    {itens.length > 0 && <Field label="Recurso encontrado">
                        {props => <Select {...props} value={itens.some(item => item.id === value) ? value : ""}
                            options={itens.map(item => ({ value: item.id, label: item.title }))}
                            onValueChange={id => {
                                const item = itens.find(item => item.id === id);
                                if (!item) return;
                                onChange(item.id);
                                setSelecionado(item);
                                setConsulta(undefined);
                                campo.current?.focus();
                            }} />}
                    </Field>}
                </div>)}
        </>}
        {tituloSelecionado && <p role="status">Recurso selecionado · {tituloSelecionado}</p>}
        <Field id="aviso-recurso-id" label="Identificador do recurso" required
            hint="Selecione um resultado ou cole o identificador do endereço da página do recurso.">
            {props => <Input {...props} value={value}
                pattern="[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}"
                onChange={event => onChange(event.target.value.trim())} />}
        </Field>
    </div>;
}
