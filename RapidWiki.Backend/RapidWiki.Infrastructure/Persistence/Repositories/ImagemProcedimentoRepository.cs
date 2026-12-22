using System.Text.RegularExpressions;
using RapidWiki.Application.Versoes;
using Microsoft.EntityFrameworkCore;
using RapidWiki.Application.Common.Authorization;
using RapidWiki.Application.Interfaces;
using RapidWiki.Domain.Entities;
using RapidWiki.Domain.Enums;

namespace RapidWiki.Infrastructure.Persistence.Repositories;

internal sealed partial class ImagemProcedimentoRepository(RapidWikiDbContext context, ICurrentUser usuario)
    : IImagemProcedimento
{
    public async Task RegistrarEnvioAsync(string nome, CancellationToken ct)
    {
        context.Set<ImagemProcedimento>().Add(new ImagemProcedimento { Nome = nome, EnviadoPorId = usuario.Id });
        await context.SaveChangesAsync(ct);
    }

    public async Task VincularAsync(Guid procedimentoId, string conteudo, string? publicado, string? rascunho,
        CancellationToken ct)
    {
        var nomes = Nomes(conteudo);
        if (nomes.Count == 0) return;

        var imagens = await context.Set<ImagemProcedimento>().Where(m => nomes.Contains(m.Nome))
            .ToDictionaryAsync(m => m.Nome, StringComparer.OrdinalIgnoreCase, ct);
        var legadas = Nomes(publicado);
        legadas.UnionWith(Nomes(rascunho));

        foreach (var nome in nomes)
        {
            if (!imagens.TryGetValue(nome, out var imagem))
            {
                if (!legadas.Contains(nome))
                    throw new UnauthorizedAccessException("Use o upload para adicionar imagens a este procedimento.");
                continue;
            }

            if (imagem.ProcedimentoId == procedimentoId) continue;
            if (imagem.ProcedimentoId.HasValue || imagem.EnviadoPorId != usuario.Id)
                throw new UnauthorizedAccessException("A imagem está indisponível para este procedimento.");

            imagem.ProcedimentoId = procedimentoId;
        }
    }

    public async Task<bool> PodeLerAsync(string nome, CancellationToken ct)
    {
        if (!NomeValido().IsMatch(nome) || !usuario.HasPermission(Permissions.Arquivos.ConsultarImagem))
            return false;

        nome = nome.ToLowerInvariant();
        var acesso = ContentAccess.From(usuario);
        var envio = await context.Set<ImagemProcedimento>().AsNoTracking()
            .SingleOrDefaultAsync(m => m.Nome == nome, ct);

        if (envio is { ProcedimentoId: null })
            return envio.EnviadoPorId == acesso.Id;

        var procedimentos = context.Procedimentos.AsNoTracking();
        if (envio?.ProcedimentoId is { } id)
            procedimentos = procedimentos.Where(p => p.Id == id);

        if (usuario.HasPermission(Permissions.Procedimentos.Consultar))
        {
            var publicados = procedimentos.Visiveis(acesso).Where(p =>
                p.Status == StatusProcedimento.Publicado && p.Conteudo.Contains(nome));
            if ((await publicados.Select(p => p.Conteudo).ToListAsync(ct)).Any(c => Nomes(c).Contains(nome)))
                return true;

            var atuais = procedimentos.Visiveis(acesso).Where(p => p.Status == StatusProcedimento.Publicado).Select(p => p.Id);
            var historicos = await VersoesPublicadasRepository.Visiveis(context, TipoPublicacao.Procedimento, acesso, atuais)
                .Where(v => v.Conteudo.Contains(nome)).Select(v => v.Conteudo).ToListAsync(ct);
            if (historicos.Any(c => Nomes(c).Contains(nome)))
                return true;
        }

        if (!acesso.PodeEditar) return false;
        var editaveis = procedimentos.Editaveis(acesso);
        if (usuario.HasPermission(Permissions.Procedimentos.ListarRascunhos) ||
            usuario.HasPermission(Permissions.Procedimentos.ConsultarEdicao))
        {
            var novos = await editaveis.Where(p => p.Status == StatusProcedimento.Rascunho &&
                p.Conteudo.Contains(nome)).Select(p => p.Conteudo).ToListAsync(ct);
            if (novos.Any(c => Nomes(c).Contains(nome))) return true;
        }

        if (!usuario.HasPermission(Permissions.Procedimentos.ConsultarEdicao)) return false;

        var revisoes = context.ProcedimentosRascunhos.AsNoTracking().Where(r =>
            r.Conteudo.Contains(nome) && editaveis.Any(p => p.Id == r.ProcedimentoId));
        if (!acesso.Global)
            revisoes = revisoes.Where(r => r.Departamentos.Any(d => d.Usuarios.Any(u => u.Id == acesso.Id)));
        if (acesso.Nivel == ContentAccess.Gestor && usuario.HasPermission(Permissions.Procedimentos.Aprovar))
            revisoes = revisoes.Union(ProcedimentoRascunhoRepository.ParaAprovacao(context, acesso)
                .AsNoTracking().Where(r => r.Conteudo.Contains(nome) &&
                    (envio == null || r.ProcedimentoId == envio.ProcedimentoId)));

        return (await revisoes.Select(r => r.Conteudo).ToListAsync(ct)).Any(c => Nomes(c).Contains(nome));
    }

    // Nomes gerados pela aplicação em URLs de imagem do Tiptap ou do Markdown legado.
    private static HashSet<string> Nomes(string? conteudo) => conteudo is null ? new(StringComparer.OrdinalIgnoreCase)
        : ImagensInternas().Matches(conteudo).Select(m => m.Groups["nome"].Value.ToLowerInvariant())
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

    [GeneratedRegex(@"\A[0-9a-f]{32}\.(?:jpe?g|png|gif|webp)\z", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex NomeValido();

    [GeneratedRegex(@"(?:arquivo/image/|(?<=[""'(<]))(?<nome>[0-9a-f]{32}\.(?:jpe?g|png|gif|webp))(?=$|[\s""')<>?#])",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ImagensInternas();
}
