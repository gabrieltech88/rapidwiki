using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using RapidWiki.Application.Avisos;
using RapidWiki.Application.Common.Authorization;
using RapidWiki.Application.Communication;
using RapidWiki.Domain.Entities;
using RapidWiki.Infrastructure.Persistence;

namespace RapidWiki.Infrastructure.Avisos;

internal sealed class AvisoAutomatico(RapidWikiDbContext db, ICommunicationOutbox outbox, TimeProvider clock) : IAvisoAutomatico
{
    internal static readonly Guid CategoriaId = new("a31d9826-5d17-4693-8433-326ad60dbf61");

    public async Task RegistrarAsync(RecursoAviso tipo, Guid recursoId, IConteudoDepartamental conteudo,
        ContentAccess publicador, bool revisao, CancellationToken ct)
    {
        var permissao = RecursoPublicadoAccess.Permissao(tipo);
        var departamentos = conteudo.Departamentos.Select(dep => dep.Id).ToArray();
        var candidatos = await (from usuario in db.Usuarios
                                join conta in db.Users on usuario.Id equals conta.Id
                                join vinculo in db.UserRoles on conta.Id equals vinculo.UserId
                                join papel in db.Roles on vinculo.RoleId equals papel.Id
                                where conta.EmailConfirmed && (papel.NormalizedName == "ADMIN" ||
                                    usuario.Departamentos.Any(dep => departamentos.Contains(dep.Id)) &&
                                    db.RoleClaims.Any(claim => claim.RoleId == papel.Id &&
                                        claim.ClaimType == Permissions.Claim && claim.ClaimValue == permissao) &&
                                    db.RoleClaims.Any(claim => claim.RoleId == papel.Id &&
                                        claim.ClaimType == Permissions.Claim &&
                                        claim.ClaimValue == Permissions.Comunicacao.ConsultarAvisos))
                                from nivel in db.RoleClaims.Where(claim => claim.RoleId == papel.Id &&
                                    claim.ClaimType == Permissions.LevelClaim).Select(claim => claim.ClaimValue).DefaultIfEmpty()
                                select new { usuario.Id, papel.NormalizedName, Nivel = nivel }).ToArrayAsync(ct);
        var destinatarios = candidatos.Where(pessoa => pessoa.NormalizedName == "ADMIN" ||
                ContentAccess.NivelDe(pessoa.Nivel) >= conteudo.NivelMinimo ||
                conteudo.AutorId == pessoa.Id && conteudo.RestritoPorId == pessoa.Id)
            .Select(pessoa => pessoa.Id).Distinct().ToArray();

        var titulo = tipo switch
        {
            RecursoAviso.Procedimento => revisao ? "Procedimento atualizado" : "Novo procedimento publicado",
            RecursoAviso.MapaMental => revisao ? "Revisão de mapa mental publicada" : "Mapa mental publicado",
            RecursoAviso.Arquivo => "Arquivo disponibilizado",
            _ => throw new ArgumentOutOfRangeException(nameof(tipo))
        };
        var categoria = await db.CategoriasAvisos.Where(item => item.Id == CategoriaId)
            .Select(item => item.Nome).SingleAsync(ct);
        var agora = clock.GetUtcNow().UtcDateTime;
        var conteudoAviso = conteudo is Procedimento procedimento
            ? $"Procedimento: {procedimento.Titulo}\nDepartamentos: {string.Join(", ", procedimento.Departamentos.Select(d => d.Nome).Order())}"
            : "Consulte o recurso relacionado e confirme a ciência neste aviso.";
        var aviso = new Aviso
        {
            AutorId = publicador.Id,
            NivelAutor = publicador.Nivel,
            CriadoEm = agora,
            Automatico = true,
            CategoriaId = CategoriaId,
            Titulo = titulo,
            Conteudo = conteudoAviso,
            FiltrosPublico = JsonSerializer.Serialize(new PublicoAviso(false, departamentos, [], [], [])),
            RecursoTipo = tipo,
            RecursoId = recursoId
        };
        aviso.Publicar(agora, categoria, destinatarios);
        db.Add(aviso);
        outbox.EnqueueInternal(new(AvisoAutomaticoNotificationAccess.Kind, aviso.Id),
            new(titulo, "Acesse o mural para consultar o aviso e confirmar a ciência."), destinatarios);
    }
}
