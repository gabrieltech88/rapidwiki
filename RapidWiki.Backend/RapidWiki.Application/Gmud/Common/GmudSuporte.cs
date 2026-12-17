using RapidWiki.Application.Common.Authorization;
using RapidWiki.Application.Exceptions;
using RapidWiki.Application.Interfaces;
using RapidWiki.Domain.Gmuds;
using GmudEntity = RapidWiki.Domain.Entities.Gmud;

namespace RapidWiki.Application.Gmuds;

/// <summary>
/// Passos repetidos pelos casos de uso da GMUD.
/// </summary>
internal static class GmudSuporte
{
    internal const string FusoHorarioDaEmpresa = "America/Sao_Paulo";

    public static async Task<GmudEntity> CarregarAsync(IGmudRepository repository, Guid id, CancellationToken cancellationToken) =>
        await repository.GetCompletaAsync(id, cancellationToken) ?? throw new GmudNaoEncontradaException();

    public static bool PerfilGestor(ICurrentUser currentUser) =>
        currentUser.IsInRole(Roles.Admin) || currentUser.IsInRole(Roles.Editor);

    /// <summary>
    /// Monta o ator da GMUD com o perfil da sessão e, do cadastro, a marca de gerente.
    /// </summary>
    public static async Task<AtorGmud> AtorAsync(ICurrentUser currentUser, IUsuarioRepository usuarioRepository)
    {
        var usuario = await usuarioRepository.GetByIdAsync(currentUser.Id)
            ?? throw new UnauthorizedAccessException("Usuário não encontrado.");

        return new AtorGmud(usuario.Id, PerfilGestor(currentUser), usuario.Gerente);
    }

    /// <summary>
    /// Confere os participantes como usuários ativos, validadores com permissão efetiva e gestores envolvidos
    /// com role de nível Gestor. A marca de gerente é consultada separadamente para a aprovação emergencial.
    /// </summary>
    public static async Task ValidarReferenciasAsync(
        DadosGmud dados,
        IUsuarioRepository usuarioRepository,
        CancellationToken cancellationToken)
    {
        var pessoas = dados.ExecutorIds
            .Concat(dados.ResponsavelTecnicoId is { } responsavelId ? [responsavelId] : [])
            .Concat(dados.PassosExecucao.Select(passo => passo?.ResponsavelUsuarioId).OfType<Guid>())
            .Distinct()
            .ToList();

        if (pessoas.Count > 0)
        {
            var ativos = await usuarioRepository.GetIdsAtivosAsync(pessoas, cancellationToken);

            if (pessoas.Any(id => !ativos.Contains(id)))
            {
                throw new GmudOperacaoInvalidaException("O responsável técnico, os executores e os responsáveis cadastrados dos passos precisam ser usuários ativos da wiki.");
            }
        }

        var avisados = dados.Comunicacoes
            .Select(comunicacao => comunicacao?.UsuarioId)
            .OfType<Guid>()
            .Distinct()
            .ToList();

        if (avisados.Count > 0)
        {
            var ativos = await usuarioRepository.GetIdsAtivosAsync(avisados, cancellationToken);

            if (avisados.Any(id => !ativos.Contains(id)))
            {
                throw new GmudOperacaoInvalidaException("Os usuários avisados na comunicação precisam ser usuários ativos da wiki.");
            }
        }

        var validadores = dados.ValidadorIds.Distinct().ToList();

        if (validadores.Count > 0)
        {
            var gestores = await usuarioRepository.GetIdsGestoresAtivosAsync(validadores, cancellationToken);

            if (validadores.Any(id => !gestores.Contains(id)))
            {
                throw new GmudOperacaoInvalidaException("Os validadores precisam ser usuários ativos com perfil Editor ou Admin.");
            }
        }

        var gestoresEnvolvidos = (dados.GestorIds ?? []).Distinct().ToList();

        if (gestoresEnvolvidos.Count > 0)
        {
            var ativos = await usuarioRepository.GetIdsNivelGestorAtivosAsync(gestoresEnvolvidos, cancellationToken);

            if (gestoresEnvolvidos.Any(id => !ativos.Contains(id)))
            {
                throw new GmudOperacaoInvalidaException("Os gestores envolvidos precisam ser usuários ativos com role de nível Gestor.");
            }
        }
    }

    /// <summary>
    /// Próximo código GMUD-AAAA-NNNN, sequencial dentro do ano no fuso da empresa.
    /// Deve ser reservado na mesma transação que confirma a mudança de status.
    /// </summary>
    public static async Task<string> ProximoCodigoAsync(IGmudRepository repository, CancellationToken cancellationToken)
    {
        var ano = AnoAtual();
        var sequencial = await repository.ReservarNumeroAsync(ano, cancellationToken);

        return $"GMUD-{ano}-{sequencial:D4}";
    }

    private static int AnoAtual()
    {
        try
        {
            return TimeZoneInfo.ConvertTimeBySystemTimeZoneId(DateTime.UtcNow, FusoHorarioDaEmpresa).Year;
        }
        catch (TimeZoneNotFoundException)
        {
            return DateTime.UtcNow.Year;
        }
    }
}
