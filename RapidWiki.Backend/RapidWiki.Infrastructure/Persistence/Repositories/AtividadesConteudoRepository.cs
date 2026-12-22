using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using RapidWiki.Application.Atividades;
using RapidWiki.Application.Common.Authorization;
using RapidWiki.Application.Versoes;
using RapidWiki.Domain.Entities;
using RapidWiki.Domain.Enums;

namespace RapidWiki.Infrastructure.Persistence.Repositories;

internal sealed class AtividadesConteudoRepository(RapidWikiDbContext db) : IAtividadesConteudo
{
    private readonly Dictionary<Guid, string> _nomes = [];

    public async Task RegistrarAsync(ContextoAtividade contexto, Guid atorId, AcaoAtividade acao, CancellationToken ct,
        MetadadosAtividade? metadados = null, bool exigeEdicao = true, DateTime? ocorridoEm = null)
    {
        if (!_nomes.TryGetValue(atorId, out var nome))
        {
            nome = await db.Usuarios.Where(u => u.Id == atorId).Select(u => u.Nome).SingleOrDefaultAsync(ct)
                ?? "Conta removida";
            _nomes.Add(atorId, nome);
        }

        db.Add(new AtividadeConteudo(contexto, atorId, nome, ocorridoEm ?? DateTime.UtcNow,
            acao, exigeEdicao, metadados is null ? null : JsonSerializer.Serialize(metadados)));
    }

    public async Task<PaginaAtividades> ListarAsync(TipoPublicacao tipo, Guid id, ContentAccess acesso,
        bool podeConsultar, bool podeConsultarEdicao, bool podeAprovar, long? antesDe, CancellationToken ct)
    {
        const int tamanhoPagina = 20;
        var publicados = VersoesPublicadasRepository.VisiveisAtuais(db, tipo, acesso).Where(atual => atual == id);
        if (!podeConsultar)
            publicados = publicados.Where(_ => false);

        var editaveis = Editaveis(tipo, acesso, podeAprovar).Where(atual => atual == id);
        if (!podeConsultarEdicao)
            editaveis = editaveis.Where(_ => false);

        if (!await publicados.AnyAsync(ct) && !await editaveis.AnyAsync(ct))
            throw new KeyNotFoundException("Conteúdo indisponível.");

        var atividades = db.Set<AtividadeConteudo>().AsNoTracking();
        atividades = tipo == TipoPublicacao.Procedimento
            ? atividades.Where(a => a.ProcedimentoId == id)
            : atividades.Where(a => a.MapaMentalId == id);
        atividades = atividades.Where(a => (!a.ExigeEdicao && publicados.Any()) || editaveis.Any());

        if (!acesso.Global)
        {
            var departamentos = db.Departamentos.Where(d => d.Usuarios.Any(u => u.Id == acesso.Id)).Select(d => d.Id);
            atividades = atividades.Where(a =>
                (a.NivelMinimo <= acesso.Nivel || a.AutorId == acesso.Id && a.RestritoPorId == acesso.Id) &&
                (!a.ExigeEdicao || a.AutorId == acesso.Id ||
                    a.NivelAutor >= ContentAccess.Editor && a.NivelAutor <= acesso.Nivel) &&
                a.Departamentos.Any(d => departamentos.Contains(d.DepartamentoId)));
        }

        if (antesDe.HasValue)
        {
            var cursorLegado = atividades.Where(a => a.Id == antesDe && a.Legado);
            atividades = atividades.Where(a => a.Legado && !cursorLegado.Any() ||
                a.Id < antesDe && (a.Legado || !cursorLegado.Any()));
        }

        // A criação legada é registrada depois das atividades já existentes no banco.
        var registros = await atividades.OrderBy(a => a.Legado)
            .ThenByDescending(a => a.Id).Take(tamanhoPagina + 1)
            .Select(a => new { a.Id, a.AtorId, a.Ator, a.OcorridoEm, a.Acao, a.RevisaoId, a.Versao,
                a.NumeroPublicacao, a.Metadados, a.Legado })
            .ToListAsync(ct);
        var itens = registros.Take(tamanhoPagina).Select(a => new ItemAtividade(a.Id, a.AtorId, a.Ator,
            DateTime.SpecifyKind(a.OcorridoEm, DateTimeKind.Utc), a.Acao.ToString(), a.RevisaoId, a.Versao,
            a.NumeroPublicacao, a.Metadados is null ? null : JsonSerializer.Deserialize<MetadadosAtividade>(a.Metadados),
            a.Legado))
            .ToArray();
        return new(itens, registros.Count > tamanhoPagina ? itens[^1].Id : null);
    }

    private IQueryable<Guid> Editaveis(TipoPublicacao tipo, ContentAccess acesso, bool podeAprovar)
    {
        if (tipo == TipoPublicacao.MapaMental)
            return MapaMentalRepository.Editaveis(db, acesso).Select(m => m.Id);

        var procedimentos = db.Procedimentos.Editaveis(acesso);
        if (!acesso.Global)
            procedimentos = procedimentos.Where(p => p.Rascunho == null ||
                p.Rascunho.Departamentos.Any(d => d.Usuarios.Any(u => u.Id == acesso.Id)));

        var ids = procedimentos.Select(p => p.Id);
        return podeAprovar
            ? ids.Union(ProcedimentoRascunhoRepository.ParaAprovacao(db, acesso).Select(r => r.ProcedimentoId))
            : ids;
    }
}
