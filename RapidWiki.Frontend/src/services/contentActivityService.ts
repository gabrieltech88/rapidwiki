import { api } from "@/api/api";

type ActivityAction = "Criacao" | "Edicao" | "InicioRevisao" | "DescarteRevisao" | "EnvioAprovacao" |
    "Aprovacao" | "Reprovacao" | "Publicacao" | "AlteracaoDepartamentos" | "AlteracaoVisibilidade";

export type ContentActivity = {
    id: number;
    atorId: string;
    ator: string;
    ocorridoEm: string;
    acao: ActivityAction;
    legado: boolean;
    revisaoId: string | null;
    versao: number;
    numeroPublicacao: number | null;
    metadados: {
        campos: Array<"titulo" | "descricao" | "conteudo"> | null;
        departamentosAdicionados: number | null;
        departamentosRemovidos: number | null;
        nivelAnterior: number | null;
        nivelNovo: number | null;
        aprovacaoId: string | null;
        automatica: boolean | null;
        departamentosAprovados: number | null;
    } | null;
};

export async function listContentActivities(path: string, before: number | undefined, signal: AbortSignal) {
    return (await api.get<{ itens: ContentActivity[]; proximoAntesDe: number | null }>(
        `${path}/atividades`, { signal, params: { antesDe: before } },
    )).data;
}
