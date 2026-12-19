using Microsoft.EntityFrameworkCore;
using RapidWiki.Application.Common.Authorization;
using RapidWiki.Application.Communication;
using RapidWiki.Application.ProcedimentoAprovacoes;
using RapidWiki.Domain.Entities;
using RapidWiki.Infrastructure.Persistence;
using RapidWiki.Infrastructure.Persistence.Repositories;

namespace RapidWiki.Infrastructure.Avisos;

internal abstract class RecursoPublicadoAccess(RapidWikiDbContext db, IProcedimentoAprovacaoRepository perfis)
    : ICommunicationResourceAccess
{
    internal const string Mapa = "mapa-mental.publicacao";
    internal const string Arquivo = "arquivo.disponibilizacao";
    protected abstract RecursoAviso Tipo { get; }
    public abstract string ResourceKind { get; }

    internal static string Permissao(RecursoAviso tipo) => tipo switch
    {
        RecursoAviso.Procedimento => Permissions.Procedimentos.Consultar,
        RecursoAviso.MapaMental => Permissions.MapasMentais.Consultar,
        RecursoAviso.Arquivo => Permissions.Arquivos.Baixar,
        _ => throw new ArgumentOutOfRangeException(nameof(tipo))
    };

    public async Task<bool> CanReadAsync(Guid userId, Guid resourceId, CancellationToken ct)
    {
        if (await perfis.AcessoAsync(userId, Permissao(Tipo), ct) is not { } acesso)
            return false;

        return Tipo == RecursoAviso.MapaMental
            ? await db.MapasMentais.Visiveis(acesso).AnyAsync(item => item.Id == resourceId && item.VersaoPublicada > 0, ct)
            : await db.Arquivos.Visiveis(acesso).AnyAsync(item => item.Id == resourceId, ct);
    }

    public string GetNotificationPath(Guid resourceId) => Tipo == RecursoAviso.MapaMental
        ? $"/mind-maps/{resourceId}" : $"/arquivo/download_arquivo/{resourceId}";
}

internal sealed class MapaPublicadoAccess(RapidWikiDbContext db, IProcedimentoAprovacaoRepository perfis)
    : RecursoPublicadoAccess(db, perfis)
{
    protected override RecursoAviso Tipo => RecursoAviso.MapaMental;
    public override string ResourceKind => Mapa;
}

internal sealed class ArquivoDisponivelAccess(RapidWikiDbContext db, IProcedimentoAprovacaoRepository perfis)
    : RecursoPublicadoAccess(db, perfis)
{
    protected override RecursoAviso Tipo => RecursoAviso.Arquivo;
    public override string ResourceKind => Arquivo;
}
