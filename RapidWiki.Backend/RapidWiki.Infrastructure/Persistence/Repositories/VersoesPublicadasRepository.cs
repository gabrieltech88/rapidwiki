using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using RapidWiki.Application.Common.Authorization;
using RapidWiki.Application.Versoes;
using RapidWiki.Domain.Entities;
using RapidWiki.Domain.Enums;

namespace RapidWiki.Infrastructure.Persistence.Repositories;

internal sealed partial class VersoesPublicadasRepository(RapidWikiDbContext db)
    : IVersoesPublicadas
{
    internal const string Autor = "NomeAutor";
    internal const string Publicador = "NomePublicador";
    internal const string Aprovacao = "DadosAprovacao";

    public async Task RegistrarAsync(VersaoPublicada versao, CancellationToken ct, AprovacaoDaVersao? aprovacao = null)
    {
        var nomes = await db.Usuarios.Where(u => u.Id == versao.AutorId || u.Id == versao.PublicadorId)
            .ToDictionaryAsync(u => u.Id, u => u.Nome, ct);
        var entrada = db.Add(versao);
        entrada.Property(Autor).CurrentValue = nomes.GetValueOrDefault(versao.AutorId, "Conta removida");
        if (versao.PublicadorId is Guid publicadorId)
            entrada.Property(Publicador).CurrentValue = nomes.GetValueOrDefault(publicadorId, "Conta removida");
        if (aprovacao is not null)
            entrada.Property(Aprovacao).CurrentValue = JsonSerializer.Serialize(aprovacao);

        if (versao.ProcedimentoId is null)
            return;

        var ids = LinksDeArquivo().Matches(versao.Conteudo).Select(m => Guid.Parse(m.Groups[1].Value))
            .Distinct().ToArray();
        if (ids.Length == 0)
            return;

        // Mantém o mesmo download e as permissões do arquivo. A FK impede exclusão concorrente.
        var arquivos = await db.Arquivos.Where(a => ids.Contains(a.Id)).Select(a => a.Id).ToListAsync(ct);
        db.AddRange(arquivos.Select(id => new ArquivoDaVersao(versao.Id, id)));
    }

    public async Task<IReadOnlyList<ResumoVersao>> ListarAsync(TipoPublicacao tipo, Guid id, ContentAccess acesso,
        long? antesDe, CancellationToken ct)
    {
        var atuais = VisiveisAtuais(db, tipo, acesso);
        if (!await atuais.ContainsAsync(id, ct))
            throw new KeyNotFoundException("Conteúdo indisponível.");

        return await Visiveis(db, tipo, acesso, atuais.Where(atual => atual == id))
            .Where(v => antesDe == null || v.Numero < antesDe)
            .OrderByDescending(v => v.Numero).Take(20)
            .Select(v => Resumo(v.Numero, v.PublicadoEm, v.PublicadorId,
                EF.Property<string?>(v, Publicador), v.CapturadoEm)).ToListAsync(ct);
    }

    public async Task<DetalheVersao?> ConsultarAsync(TipoPublicacao tipo, Guid id, ContentAccess acesso,
        long numero, CancellationToken ct)
    {
        var atuais = VisiveisAtuais(db, tipo, acesso).Where(atual => atual == id);
        var dados = await Visiveis(db, tipo, acesso, atuais).Where(v => v.Numero == numero)
            .Select(v => new { Versao = v, Autor = EF.Property<string>(v, Autor),
                Publicador = EF.Property<string?>(v, Publicador), Aprovacao = EF.Property<string?>(v, Aprovacao) })
            .SingleOrDefaultAsync(ct);
        if (dados is null)
            return null;

        var v = dados.Versao;
        return new(Resumo(v.Numero, v.PublicadoEm, v.PublicadorId, dados.Publicador, v.CapturadoEm),
            v.Titulo, v.Descricao, v.AutorId, dados.Autor, v.Departamentos, v.NivelMinimo, v.NivelRestricao,
            v.RestritoPorId, dados.Aprovacao is null ? null : JsonSerializer.Deserialize<AprovacaoDaVersao>(dados.Aprovacao),
            v.Conteudo);
    }

    private static ResumoVersao Resumo(long numero, DateTime? publicadoEm, Guid? publicadorId,
        string? publicador, DateTime? capturadoEm) =>
        new(numero, EmUtc(publicadoEm), publicadorId, publicador, EmUtc(capturadoEm));

    private static DateTime? EmUtc(DateTime? data) =>
        data is DateTime valor ? DateTime.SpecifyKind(valor, DateTimeKind.Utc) : null;

    internal static IQueryable<Guid> VisiveisAtuais(RapidWikiDbContext db, TipoPublicacao tipo, ContentAccess acesso) =>
        tipo == TipoPublicacao.Procedimento
            ? db.Procedimentos.Visiveis(acesso).Where(p => p.Status == StatusProcedimento.Publicado).Select(p => p.Id)
            : db.MapasMentais.Visiveis(acesso).Where(m => m.VersaoPublicada > 0).Select(m => m.Id);

    internal static IQueryable<VersaoPublicada> Visiveis(RapidWikiDbContext db, TipoPublicacao tipo,
        ContentAccess acesso, IQueryable<Guid> atuais)
    {
        var versoes = db.Set<VersaoPublicada>().AsNoTracking();
        versoes = tipo == TipoPublicacao.Procedimento
            ? versoes.Where(v => v.ProcedimentoId.HasValue && atuais.Contains(v.ProcedimentoId.Value))
            : versoes.Where(v => v.MapaMentalId.HasValue && atuais.Contains(v.MapaMentalId.Value));

        if (acesso.Global)
            return versoes;

        var departamentos = db.Departamentos.Where(d => d.Usuarios.Any(u => u.Id == acesso.Id)).Select(d => d.Id);
        return versoes.Where(v => (v.NivelMinimo <= acesso.Nivel || v.AutorId == acesso.Id && v.RestritoPorId == acesso.Id)
            && v.Departamentos.Any(d => departamentos.Contains(d.DepartamentoId)));
    }

    [GeneratedRegex(@"/arquivo/download_arquivo/([0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12})(?=$|[\s""'<>()[\]?#])",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex LinksDeArquivo();
}

internal sealed record ArquivoDaVersao(Guid VersaoId, Guid ArquivoId);
