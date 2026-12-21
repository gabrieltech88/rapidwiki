using Microsoft.EntityFrameworkCore;
using RapidWiki.Application.Avisos;
using RapidWiki.Application.Common.Authorization;
using RapidWiki.Application.Exceptions;
using RapidWiki.Domain.Entities;

namespace RapidWiki.Infrastructure.Avisos;

internal sealed partial class AvisoRepository
{
    private DbSet<CienciaAviso> Ciencias => db.Set<CienciaAviso>();
    private DbSet<VersaoAviso> Versoes => db.Set<VersaoAviso>();

    private IQueryable<Aviso> PendentesDeCiencia(IQueryable<Aviso> avisos, Guid usuarioId) =>
        avisos.Where(item => item.PublicadoEm != null && (item.Automatico || item.CienciaManual) &&
            item.Destinatarios.Any(dest => dest.UsuarioId == usuarioId) &&
            !Ciencias.Any(ciencia => ciencia.AvisoId == item.Id && ciencia.Versao == item.VersaoAtual &&
                ciencia.UsuarioId == usuarioId && ciencia.ConfirmadaEm != null));

    public async Task<bool> RegistrarCienciaAsync(Guid usuarioId, Guid id, int versao, bool confirmar,
        OrigemCiencia origem, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var aviso = await BloquearAsync(id, ct);
        if (aviso?.PublicadoEm is null || versao <= 0 || versao > aviso.VersaoAtual ||
            !await db.Set<DestinatarioAviso>().AnyAsync(dest => dest.AvisoId == id && dest.UsuarioId == usuarioId, ct) ||
            !await Ativos().AnyAsync(usuario => usuario.Id == usuarioId, ct) ||
            aviso.Automatico && aviso.RecursoTipo == RecursoAviso.Procedimento &&
            await RecursoPathAsync(usuarioId, aviso.RecursoTipo, aviso.RecursoId, ct) is null)
            return false;

        var ciencia = await Ciencias.SingleOrDefaultAsync(item =>
            item.AvisoId == id && item.Versao == versao && item.UsuarioId == usuarioId, ct);
        if (confirmar)
        {
            if (ciencia?.ConfirmadaEm is not null)
                return true;
            if (!aviso.RequerCiencia)
                throw new ConflictException("Este aviso não solicita confirmação de ciência.");
            if (versao != aviso.VersaoAtual)
                throw new ConflictException("Há uma versão mais recente. Reabra o aviso antes de confirmar a ciência.");
        }

        if (ciencia is null)
        {
            ciencia = new CienciaAviso { AvisoId = id, Versao = versao, UsuarioId = usuarioId };
            Ciencias.Add(ciencia);
        }

        var agora = Agora;
        ciencia.Visualizar(agora, origem.Ip, origem.UserAgent);
        if (confirmar)
            ciencia.Confirmar(agora, origem.Ip, origem.UserAgent);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return true;
    }

    public async Task<IReadOnlyList<VersaoAvisoResumo>?> VersoesAsync(ContentAccess acesso, bool podeAuditar, Guid id,
        CancellationToken ct)
    {
        if (!await PodeAuditarAsync(acesso, podeAuditar, id, ct))
            return null;

        var versoes = await Versoes.Where(item => item.AvisoId == id).OrderByDescending(item => item.Numero)
            .Select(item => new { item.Numero, item.Titulo, item.Prioridade, item.CriadaEm }).ToListAsync(ct);
        return versoes.ConvertAll(item => new VersaoAvisoResumo(item.Numero, item.Titulo, item.Prioridade, Utc(item.CriadaEm)!.Value));
    }

    public async Task<IndicadoresAviso?> IndicadoresAsync(ContentAccess acesso, bool podeAuditar, Guid id, int versao,
        int pagina, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        if (!await PodeAuditarAsync(acesso, podeAuditar, id, ct))
            return null;
        var snapshot = await Versoes.AsNoTracking().SingleOrDefaultAsync(item => item.AvisoId == id && item.Numero == versao, ct);
        if (snapshot is null)
            return null;

        var destinatarios = db.Set<DestinatarioAviso>().Where(item => item.AvisoId == id);
        var registros = Ciencias.Where(item => item.AvisoId == id && item.Versao == versao);
        var total = await destinatarios.CountAsync(ct);
        var vistas = await registros.CountAsync(item => item.VisualizadaEm != null, ct);
        var confirmadas = await registros.CountAsync(item => item.ConfirmadaEm != null, ct);
        var pessoas = await (from dest in destinatarios
                             join ciencia in registros on dest.UsuarioId equals ciencia.UsuarioId into ciencias
                             from ciencia in ciencias.DefaultIfEmpty()
                             join usuario in db.Usuarios on dest.UsuarioId equals usuario.Id into usuarios
                             from usuario in usuarios.DefaultIfEmpty()
                             orderby usuario.Nome, dest.UsuarioId
                             select new { dest.UsuarioId, usuario.Nome,
                                 VisualizadaEm = ciencia == null ? null : ciencia.VisualizadaEm,
                                 ConfirmadaEm = ciencia == null ? null : ciencia.ConfirmadaEm })
            .Skip((pagina - 1) * TamanhoPagina).Take(TamanhoPagina + 1).ToListAsync(ct);
        await tx.CommitAsync(ct);

        return new(ResumoVersao(snapshot), snapshot.Conteudo, snapshot.RequerCiencia, total, vistas, confirmadas,
            snapshot.RequerCiencia ? total - confirmadas : 0, Percentual(vistas, total),
            snapshot.RequerCiencia ? Percentual(confirmadas, total) : null,
            pessoas.Take(TamanhoPagina).Select(item => new CienciaIndividual(item.UsuarioId, item.Nome ?? "Conta removida",
                Utc(item.VisualizadaEm), Utc(item.ConfirmadaEm))).ToArray(), pessoas.Count > TamanhoPagina);
    }

    public async Task<HistoricoCiencia?> HistoricoAsync(ContentAccess acesso, bool podeAuditar, Guid id,
        Guid destinatario, CancellationToken ct)
    {
        if (!await PodeAuditarAsync(acesso, podeAuditar, id, ct) ||
            !await db.Set<DestinatarioAviso>().AnyAsync(item => item.AvisoId == id && item.UsuarioId == destinatario, ct))
            return null;

        var nome = await db.Usuarios.Where(item => item.Id == destinatario).Select(item => item.Nome).SingleOrDefaultAsync(ct);
        var registros = Ciencias.Where(item => item.AvisoId == id && item.UsuarioId == destinatario);
        var versoes = await (from versao in Versoes
                             where versao.AvisoId == id
                             join ciencia in registros on versao.Numero equals ciencia.Versao into ciencias
                             from ciencia in ciencias.DefaultIfEmpty()
                             orderby versao.Numero descending
                             select new { versao.Numero,
                                 VisualizadaEm = ciencia == null ? null : ciencia.VisualizadaEm,
                                 ConfirmadaEm = ciencia == null ? null : ciencia.ConfirmadaEm }).ToListAsync(ct);

        return new(nome ?? "Conta removida", versoes.Select(item =>
            new CienciaPorVersao(item.Numero, Utc(item.VisualizadaEm), Utc(item.ConfirmadaEm))).ToArray());
    }

    internal async Task LimparMetadadosCienciaAsync(CancellationToken ct)
    {
        var limite = Agora.AddDays(-90);
        await Ciencias.Where(item => item.VisualizadaEm < limite &&
                (item.VisualizacaoIp != null || item.VisualizacaoUserAgent != null))
            .ExecuteUpdateAsync(set => set.SetProperty(item => item.VisualizacaoIp, (string?)null)
                .SetProperty(item => item.VisualizacaoUserAgent, (string?)null), ct);
        await Ciencias.Where(item => item.ConfirmadaEm < limite &&
                (item.ConfirmacaoIp != null || item.ConfirmacaoUserAgent != null))
            .ExecuteUpdateAsync(set => set.SetProperty(item => item.ConfirmacaoIp, (string?)null)
                .SetProperty(item => item.ConfirmacaoUserAgent, (string?)null), ct);
    }

    private async Task<bool> PodeAuditarAsync(ContentAccess acesso, bool podeAuditar, Guid id, CancellationToken ct)
    {
        var escopo = await EscopoAsync(acesso, ct);
        var gerenciaveis = Gerenciaveis(acesso, escopo);
        return await ComProcedimentoAcessivel(Avisos, acesso).AnyAsync(item => item.Id == id && item.PublicadoEm != null &&
            (item.AutorId == acesso.Id || podeAuditar && gerenciaveis.Any(gerenciavel => gerenciavel.Id == item.Id)), ct);
    }

    private static VersaoAvisoResumo ResumoVersao(VersaoAviso item) =>
        new(item.Numero, item.Titulo, item.Prioridade, Utc(item.CriadaEm)!.Value);

    private static decimal Percentual(int quantidade, int total) =>
        total == 0 ? 0 : Math.Round(100m * quantidade / total, 2);
}
