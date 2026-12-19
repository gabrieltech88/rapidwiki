using Microsoft.EntityFrameworkCore;
using RapidWiki.Domain.Entities;

namespace RapidWiki.Infrastructure.Persistence;

public partial class RapidWikiDbContext
{
    private static void MapearAtividades(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<AtividadeConteudo>(atividade =>
        {
            atividade.ToTable("AtividadesConteudo");
            atividade.HasIndex(a => new { a.ProcedimentoId, a.Id });
            atividade.HasIndex(a => new { a.MapaMentalId, a.Id });
            atividade.Property(a => a.Acao).HasConversion<string>().HasMaxLength(32);
            atividade.OwnsMany(a => a.Departamentos, departamento =>
            {
                departamento.ToTable("AtividadesConteudoDepartamentos");
                departamento.WithOwner().HasForeignKey("AtividadeId");
                departamento.HasKey("AtividadeId", nameof(DepartamentoDaAtividade.DepartamentoId));
            });
        });
    }
}
