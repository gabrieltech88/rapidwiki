namespace RapidWiki.Domain.Entities;

public sealed class CategoriaAviso
{
    public const int TamanhoMaximoNome = 100;

    private CategoriaAviso() { }

    public CategoriaAviso(string nome)
    {
        Id = Guid.NewGuid();
        Renomear(nome);
        Ativa = true;
    }

    public Guid Id { get; private set; }
    public string Nome { get; private set; } = null!;
    public bool Ativa { get; private set; }

    public void Renomear(string nome)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(nome);
        nome = nome.Trim();
        if (nome.Length > TamanhoMaximoNome)
            throw new ArgumentException($"O nome deve ter até {TamanhoMaximoNome} caracteres.", nameof(nome));

        Nome = nome;
    }

    public void DefinirStatus(bool ativa) => Ativa = ativa;
}
