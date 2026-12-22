using RapidWiki.Application.Common.Authorization;
using RapidWiki.Application.Communication;
using RapidWiki.Application.Interfaces;
using RapidWiki.Application.ProcedimentoAprovacoes;
using RapidWiki.Domain.Enums;

namespace RapidWiki.Infrastructure.Communication;

internal abstract class ProcedimentoNotificationAccess(IProcedimentoAprovacaoRepository acesso,
    IProcedimentoRepository procedimentos, IProcedimentoRascunhoRepository rascunhos) : ICommunicationResourceAccess
{
    public abstract string ResourceKind { get; }
    private bool Publicado => ResourceKind == ProcedimentoComunicacao.Publicacao;

    public async Task<bool> CanReadAsync(Guid userId, Guid resourceId, CancellationToken ct)
    {
        var permissao = Publicado ? Permissions.Procedimentos.Consultar : Permissions.Procedimentos.ConsultarEdicao;
        if (await acesso.AcessoAsync(userId, permissao, ct) is not { } perfil)
            return false;
        if (Publicado)
            return (await procedimentos.GetByIdByUserAsync(resourceId, perfil, ct))?.Status == StatusProcedimento.Publicado;

        var procedimento = await procedimentos.GetByIdForUpdateAsync(resourceId, perfil, ct);
        if (procedimento is not null &&
            (procedimento.Rascunho is null || await rascunhos.GetByProcedimentoIdByUserAsync(resourceId, perfil, ct) is not null))
            return true;

        return perfil.Nivel == ContentAccess.Gestor &&
            await acesso.AcessoAsync(userId, Permissions.Procedimentos.Aprovar, ct) == perfil &&
            await rascunhos.ObterParaAprovacaoAsync(resourceId, perfil, ct) is not null;
    }

    public string GetNotificationPath(Guid resourceId) =>
        Publicado ? $"/procedures/{resourceId}" : $"/procedures/{resourceId}/edit";
}

internal sealed class ProcedimentoSolicitacaoAccess(IProcedimentoAprovacaoRepository acesso,
    IProcedimentoRepository procedimentos, IProcedimentoRascunhoRepository rascunhos)
    : ProcedimentoNotificationAccess(acesso, procedimentos, rascunhos)
{
    public override string ResourceKind => ProcedimentoComunicacao.Solicitacao;
}

internal sealed class ProcedimentoDecisaoAccess(IProcedimentoAprovacaoRepository acesso,
    IProcedimentoRepository procedimentos, IProcedimentoRascunhoRepository rascunhos)
    : ProcedimentoNotificationAccess(acesso, procedimentos, rascunhos)
{
    public override string ResourceKind => ProcedimentoComunicacao.Decisao;
}

internal sealed class ProcedimentoPublicacaoAccess(IProcedimentoAprovacaoRepository acesso,
    IProcedimentoRepository procedimentos, IProcedimentoRascunhoRepository rascunhos)
    : ProcedimentoNotificationAccess(acesso, procedimentos, rascunhos)
{
    public override string ResourceKind => ProcedimentoComunicacao.Publicacao;
}
