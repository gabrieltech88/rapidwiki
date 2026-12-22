using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace RapidWiki.Infrastructure.Persistence;

internal sealed class RegistroAuditoriaAdministrativa
{
    public Guid Id { get; private set; } = Guid.NewGuid();
    public Guid OperacaoId { get; private set; }
    public Guid AtorId { get; private set; }
    public DateTime DataUtc { get; private set; }
    public string Operacao { get; private set; } = null!;
    public string Recurso { get; private set; } = null!;
    public Guid RecursoId { get; private set; }
    public string? Antes { get; private set; }
    public string? Depois { get; private set; }

    private RegistroAuditoriaAdministrativa() { }

    internal RegistroAuditoriaAdministrativa(Guid operacaoId, Guid atorId, DateTime dataUtc,
        string operacao, string recurso, Guid recursoId, string? antes, string? depois)
    {
        OperacaoId = operacaoId;
        AtorId = atorId;
        DataUtc = dataUtc;
        Operacao = operacao;
        Recurso = recurso;
        RecursoId = recursoId;
        Antes = antes;
        Depois = depois;
    }

    internal static void Configurar(EntityTypeBuilder<RegistroAuditoriaAdministrativa> registro)
    {
        registro.ToTable("AuditoriaAdministrativa");
        registro.Property(item => item.Id).ValueGeneratedNever();
        registro.Property(item => item.Recurso).HasMaxLength(40);
        registro.Property(item => item.Operacao).HasMaxLength(12);
        registro.Property(item => item.Antes).HasColumnType("json");
        registro.Property(item => item.Depois).HasColumnType("json");
        registro.HasIndex(item => new { item.Recurso, item.RecursoId, item.DataUtc });
        registro.HasIndex(item => item.OperacaoId);
    }
}
