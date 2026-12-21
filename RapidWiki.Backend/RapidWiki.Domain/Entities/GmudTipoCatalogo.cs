using RapidWiki.Domain.Enums;
using RapidWiki.Domain.Gmuds;

namespace RapidWiki.Domain.Entities;

public sealed class GmudTipoCatalogo
{
    public const int NomeMaximo = 120;
    public const int DescricaoMaxima = 500;

    public TipoGmud Id { get; private set; }
    public string Nome { get; private set; } = string.Empty;
    public string Descricao { get; private set; } = string.Empty;
    public bool Ativa { get; private set; }

    private GmudTipoCatalogo() { }

    public void Atualizar(string nome, string? descricao)
    {
        var nomeNormalizado = nome.Trim();
        var descricaoNormalizada = descricao?.Trim() ?? string.Empty;
        if (nomeNormalizado.Length is 0 or > NomeMaximo || nomeNormalizado.Any(char.IsControl))
            throw new GmudOperacaoInvalidaException("Informe um nome válido para o tipo de GMUD.");
        if (descricaoNormalizada.Length > DescricaoMaxima)
            throw new GmudOperacaoInvalidaException($"A descrição deve ter até {DescricaoMaxima} caracteres.");

        Nome = nomeNormalizado;
        Descricao = descricaoNormalizada;
    }

    public void DefinirStatus(bool ativa) => Ativa = ativa;
}
