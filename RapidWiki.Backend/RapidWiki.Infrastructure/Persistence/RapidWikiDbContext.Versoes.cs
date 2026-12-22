using Microsoft.EntityFrameworkCore;
using RapidWiki.Domain.Entities;
using RapidWiki.Infrastructure.Persistence.Repositories;

namespace RapidWiki.Infrastructure.Persistence;

public partial class RapidWikiDbContext
{
    private static void MapearVersoes(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<VersaoPublicada>(versao =>
        {
            versao.ToTable("VersoesPublicadas");
            versao.HasIndex(v => new { v.ProcedimentoId, v.Numero }).IsUnique();
            versao.HasIndex(v => new { v.MapaMentalId, v.Numero }).IsUnique();
            versao.HasOne<Procedimento>().WithMany().HasForeignKey(v => v.ProcedimentoId).OnDelete(DeleteBehavior.Cascade);
            versao.HasOne<MapaMental>().WithMany().HasForeignKey(v => v.MapaMentalId).OnDelete(DeleteBehavior.Cascade);
            versao.Property<string>(VersoesPublicadasRepository.Autor).IsRequired();
            versao.Property<string>(VersoesPublicadasRepository.Publicador).IsRequired(false);
            versao.Property<string>(VersoesPublicadasRepository.Aprovacao).IsRequired(false);
            versao.OwnsMany(v => v.Departamentos, departamento =>
            {
                departamento.ToTable("VersoesPublicadasDepartamentos");
                departamento.WithOwner().HasForeignKey("VersaoId");
                departamento.HasKey("VersaoId", nameof(DepartamentoDaVersao.DepartamentoId));
            });
        });

        modelBuilder.Entity<ArquivoDaVersao>(arquivo =>
        {
            arquivo.ToTable("VersoesPublicadasArquivos");
            arquivo.HasKey(a => new { a.VersaoId, a.ArquivoId });
            arquivo.HasOne<VersaoPublicada>().WithMany().HasForeignKey(a => a.VersaoId).OnDelete(DeleteBehavior.Cascade);
            arquivo.HasOne<Arquivo>().WithMany().HasForeignKey(a => a.ArquivoId).OnDelete(DeleteBehavior.Restrict);
        });
    }
}
