using RapidWiki.Application.Communication;

namespace RapidWiki.Application.ProcedimentoAprovacoes;

public static class ProcedimentoComunicacao
{
    public const string Solicitacao = "procedimento.aprovacao.solicitacao";
    public const string Decisao = "procedimento.aprovacao.decisao";
    public const string Publicacao = "procedimento.publicacao";

    public static void RegistrarPublicacao(this ICommunicationOutbox outbox, Guid id, params Guid[] destinatarios) =>
        outbox.Registrar(id, Publicacao, "Procedimento publicado",
            "A versão publicada está disponível para consulta.", destinatarios);

    public static void Registrar(this ICommunicationOutbox outbox, Guid id, string tipo, string assunto,
        string texto, IEnumerable<Guid> destinatarios) =>
        outbox.EnqueueInternal(new(tipo, id), new(assunto, texto), destinatarios);
}
