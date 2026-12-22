namespace RapidWiki.Domain.Entities;

public sealed class ImagemProcedimento
{
    public string Nome { get; init; } = null!;
    public Guid EnviadoPorId { get; init; }
    public Guid? ProcedimentoId { get; set; }
}
