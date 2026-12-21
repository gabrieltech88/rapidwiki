using System.Globalization;
using QuestPDF.Fluent;
using QuestPDF.Infrastructure;
using RapidWiki.Application.Gmuds;
using RapidWiki.Domain.Enums;
using RapidWiki.Domain.Gmuds;

namespace RapidWiki.Infrastructure.Services.GmudPdf;

internal sealed class GmudPdfLayout(DateTime emitidoEm, CancellationToken cancellationToken)
{
    private static readonly CultureInfo Cultura = CultureInfo.GetCultureInfo("pt-BR");
    private static readonly TimeZoneInfo Brasilia = TimeZoneInfo.FindSystemTimeZoneById("America/Sao_Paulo");

    public void Compor(ColumnDescriptor column, GmudDetalheDto gmud)
    {
        column.Spacing(10);
        column.Item().PaddingTop(6).Column(titulo =>
        {
            titulo.Spacing(3);
            titulo.Item().Text(gmud.Codigo ?? "GMUD sem código").FontSize(11).SemiBold().FontColor("#454952");
            titulo.Item().Text(gmud.Titulo).FontSize(21).Bold();
            titulo.Item().Text($"Emitido em {Data(emitidoEm)} · Horário de Brasília").FontSize(9).FontColor("#454952");
        });

        Dados(column, "Identificação",
            ("Tipo", gmud.TipoNome),
            ("Prioridade", gmud.Prioridade switch { PrioridadeGmud.Media => "Média", PrioridadeGmud.Critica => "Crítica", _ => gmud.Prioridade.ToString() }),
            ("Status", GmudTextos.Status(gmud.Status)),
            ("Solicitante", gmud.Solicitante.Nome),
            ("Responsável técnico", gmud.ResponsavelTecnico?.Nome),
            ("Criada em", Data(gmud.CriadoEm)),
            ("Atualizada em", Data(gmud.AtualizadoEm)));

        Dados(column, "Descrição e objetivo",
            ("O que será feito", gmud.OQueSeraFeito),
            ("Justificativa", gmud.Justificativa),
            ("Ambientes afetados", string.Join(" · ", gmud.AmbientesAfetados)),
            ("Departamentos impactados", string.Join(" · ", gmud.DepartamentosImpactados.Select(item => item.Nome))),
            ("Protocolos IXC", string.Join(" · ", gmud.ProtocolosIxc)),
            ("Documentação", string.Join("\n", gmud.Documentacoes)));

        Dados(column, "Impacto e riscos",
            ("Indisponibilidade prevista", SimNao(gmud.HaveraIndisponibilidade)),
            ("Duração estimada", gmud.DuracaoIndisponibilidadeMinutos is { } minutos ? $"{minutos} min" : null),
            ("Possível impacto em clientes", SimNao(gmud.ImpactaClientes)),
            ("Quantidade estimada de clientes", gmud.QuantidadeClientes?.ToString("N0", Cultura)),
            ("Observação sobre clientes", gmud.ObservacaoClientes),
            ("Nível de risco", gmud.Risco == NivelRisco.Medio ? "Médio" : gmud.Risco.ToString()),
            ("Risco da execução", gmud.RiscoExecucao),
            ("Risco da não implementação", gmud.RiscoNaoImplementacao));

        Dados(column, "Janela e backup",
            ("Início previsto", Data(gmud.InicioPrevisto)),
            ("Fim previsto", Data(gmud.FimPrevisto)),
            ("Deadline", Data(gmud.Deadline)),
            ("Data alternativa", Data(gmud.DataAlternativa)),
            ("Backup de dados necessário", SimNao(gmud.PrecisaBackup)),
            ("Responsável pelo backup", gmud.BackupResponsavel),
            ("Backup agendado para", Data(gmud.BackupEm)));

        Dados(column, "Equipe e recursos",
            ("Responsável técnico", gmud.ResponsavelTecnico?.Nome),
            ("Executores", string.Join(", ", gmud.Executores.Select(executor => executor.Nome))),
            ("Validadores", string.Join(", ", gmud.Validadores.Select(validador => validador.Usuario.Nome))),
            ("Recursos necessários", gmud.RecursosNecessarios));

        Tabela(column, "Plano de execução",
            ["Passo", "Responsável", "Situação", "Registro"], [3, 1.4f, 1, 1.6f],
            gmud.PassosExecucao.Select(passo => new string?[]
            {
                $"{passo.Ordem}. {passo.Descricao}", passo.Responsavel, passo.Status.ToString(),
                Registro(passo.ExecutadoEm, passo.ExecutadoPor?.Nome)
            }));

        Tabela(column, "Plano de comunicação",
            ["Parte e contato", "Canal e momento", "Envio"], [2.4f, 1.4f, 2],
            gmud.Comunicacoes.Select(item => new string?[]
            {
                $"{item.Ordem}. {Texto(item.Parte)}\n{Texto(item.Contato)}",
                $"{Texto(item.Canal == CanalComunicacao.Email ? "E-mail" : item.Canal?.ToString())}\n" +
                Texto(item.Momento == MomentoComunicacao.Inicio ? "Início" : item.Momento?.ToString()),
                $"{(item.Enviada ? "Enviada" : "Não enviada")}\n{Registro(item.EnviadaEm, item.EnviadaPor?.Nome)}"
            }));

        if (gmud.Tipo == TipoGmud.Normal)
        {
            Tabela(column, "Validações do plano",
                ["Validador", "Posição", "Data", "Observação"], [1.6f, 1.2f, 1.4f, 2.8f],
                gmud.Validadores.Select(item => new string?[]
                {
                    item.Usuario.Nome, item.StatusValidacao switch
                    {
                        StatusValidacao.DeAcordo => "De acordo",
                        StatusValidacao.NaoDeAcordo => "Não de acordo",
                        _ => "Pendente"
                    }, Data(item.ValidadoEm), item.ObservacaoValidacao
                }));
        }

        if (gmud.Tipo == TipoGmud.Emergencial)
        {
            Dados(column, "Aprovação gerencial",
                ("Situação", gmud.Aprovador is not null ? "Aprovada" : gmud.AprovacaoPendente ? "Aguardando gerente" : null),
                ("Gerente", gmud.Aprovador?.Nome),
                ("Data da aprovação", Data(gmud.AprovadoEm)),
                ("Parecer", gmud.ParecerAprovacao));
        }

        Dados(column, "Execução e resultado",
            ("Início real", Data(gmud.InicioReal)),
            ("Fim real", Data(gmud.FimReal)),
            ("Resultado", gmud.Resultado == ResultadoGmud.SucessoComRessalvas ? "Sucesso com ressalvas" : gmud.Resultado?.ToString()),
            ("Observações de encerramento", gmud.ObservacoesEncerramento),
            ("Conclusão", Data(gmud.ConcluidaEm)),
            ("Prazo para registrar ocorrências", Data(gmud.OcorrenciasAte)));

        Tabela(column, "Avaliações da execução",
            ["Validador", "Avaliação", "Data", "Comentário"], [1.6f, 1.2f, 1.4f, 2.8f],
            gmud.Validadores.Select(item => new string?[]
            {
                item.Usuario.Nome, item.StatusAvaliacao switch
                {
                    StatusAvaliacao.SemRessalvas => "Sem ressalvas",
                    StatusAvaliacao.ComRessalvas => "Com ressalvas",
                    _ => "Pendente"
                }, Data(item.AvaliadoEm), item.ComentarioAvaliacao
            }));

        Tabela(column, "Ocorrências",
            ["Tipo e setor", "Registro", "Descrição"], [1.8f, 1.6f, 3.6f],
            gmud.Ocorrencias.Select(item => new string?[]
            {
                $"{(item.Tipo == TipoOcorrencia.ImpactoAcimaDoPrevisto ? "Impacto acima do previsto" : item.Tipo.ToString())}\n{Texto(item.Departamento?.Nome)}",
                Registro(item.RegistradaEm, item.RegistradaPor.Nome), item.Descricao
            }));

        Tabela(column, "Histórico de ações",
            ["Data e autor", "Ação e status", "Comentário"], [1.9f, 2.2f, 2.9f],
            gmud.Historico.OrderByDescending(item => item.Data).Select(item => new string?[]
            {
                $"{Data(item.Data)}\n{item.Usuario.Nome}\n{(item.Papel == PapelGmud.ResponsavelTecnico ? "Responsável técnico" : item.Papel.ToString())}",
                $"{Acao(item.Acao)}\n{(item.StatusAnterior is { } anterior && anterior != item.StatusNovo
                    ? $"{GmudTextos.Status(anterior)} → " : "")}{GmudTextos.Status(item.StatusNovo)}",
                item.Comentario
            }));
    }

    private void Dados(ColumnDescriptor column, string titulo, params (string Rotulo, string? Valor)[] dados) =>
        Tabela(column, titulo, ["Campo", "Informação"], [1, 2.6f],
            dados.Select(item => new[] { item.Rotulo, item.Valor }));

    private void Tabela(ColumnDescriptor column, string titulo, string[] cabecalhos, float[] larguras, IEnumerable<string?[]> dados)
    {
        cancellationToken.ThrowIfCancellationRequested();
        column.Item().EnsureSpace(66).Column(section =>
        {
            section.Item().PaddingBottom(4).Text(titulo).FontSize(13).Bold();
            var linhas = dados.ToArray();
            if (linhas.Length == 0)
            {
                section.Item().Text("Nenhum registro.").FontColor("#454952");
                return;
            }

            section.Item().Table(table =>
            {
                table.ColumnsDefinition(columns =>
                {
                    foreach (var largura in larguras)
                        columns.RelativeColumn(largura);
                });
                table.Header(header =>
                {
                    foreach (var cabecalho in cabecalhos)
                    {
                        Celula(header.Cell().Background("#edf0f4")).Text(cabecalho).SemiBold();
                    }
                });
                foreach (var linha in linhas)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    foreach (var valor in linha)
                        Celula(table.Cell()).Text(Texto(valor));
                }
            });
        });
    }

    private static IContainer Celula(IContainer container) =>
        container.BorderBottom(0.55f).BorderColor("#dddfe4").PaddingVertical(4).PaddingHorizontal(6);

    private static string Data(DateTime? data) => data is { } valor
        ? TimeZoneInfo.ConvertTimeFromUtc(
            valor.Kind == DateTimeKind.Local ? valor.ToUniversalTime() : DateTime.SpecifyKind(valor, DateTimeKind.Utc),
            Brasilia).ToString("dd/MM/yyyy HH:mm", Cultura)
        : "—";

    private static string Registro(DateTime? data, string? usuario) =>
        data is null ? "—" : $"{Data(data)}\n{Texto(usuario)}";

    private static string Texto(string? valor) => string.IsNullOrWhiteSpace(valor) ? "—" : valor;
    private static string SimNao(bool valor) => valor ? "Sim" : "Não";

    private static string Acao(AcaoGmud acao) => acao switch
    {
        AcaoGmud.Criada => "Criação",
        AcaoGmud.Editada => "Edição",
        AcaoGmud.DepartamentosImpactadosAlterados => "Departamentos impactados alterados",
        AcaoGmud.Enviada => "Envio para validação",
        AcaoGmud.ValidacaoRegistrada => "Validação registrada",
        AcaoGmud.Aprovada => "Aprovação",
        AcaoGmud.Devolvida => "Devolução ao rascunho",
        AcaoGmud.Cancelada => "Cancelamento",
        AcaoGmud.AlteradaAposAprovacao => "Alteração após aprovação",
        AcaoGmud.ExecucaoIniciada => "Início da execução",
        AcaoGmud.ExecucaoEncerrada => "Encerramento da execução",
        AcaoGmud.AvaliacaoRegistrada => "Avaliação registrada",
        AcaoGmud.Concluida => "Conclusão",
        _ => acao.ToString()
    };
}
