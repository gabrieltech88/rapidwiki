using System.Net;
using Microsoft.EntityFrameworkCore;
using RapidWiki.Domain.Entities;
using RapidWiki.Infrastructure.Communication;
using RapidWiki.Infrastructure.Persistence;

namespace RapidWiki.Tests.Authorization;

internal static class PublicationAssertions
{
    internal static async Task FalhaNaOutboxRevertePublicacaoAsync(RapidWikiDbContext db,
        Func<Task<HttpResponseMessage>> publicar)
    {
        var antes = await ContarRegistrosAsync(db);
        await db.Database.ExecuteSqlRawAsync("""
            CREATE TRIGGER FalharOutboxDaPublicacao BEFORE INSERT ON CommunicationOutbox FOR EACH ROW
            SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'Falha de outbox simulada'
            """);
        try
        {
            using var resposta = await publicar();
            Assert.Equal(HttpStatusCode.InternalServerError, resposta.StatusCode);
            Assert.Equal(antes, await ContarRegistrosAsync(db));
        }
        finally
        {
            await db.Database.ExecuteSqlRawAsync("DROP TRIGGER FalharOutboxDaPublicacao");
        }
    }

    private static async Task<(int Versoes, int Atividades, int Avisos, int Eventos)> ContarRegistrosAsync(
        RapidWikiDbContext db) =>
        (await db.Set<VersaoPublicada>().CountAsync(), await db.Set<AtividadeConteudo>().CountAsync(),
            await db.Set<Aviso>().CountAsync(), await db.Set<OutboxEvent>().CountAsync());
}
