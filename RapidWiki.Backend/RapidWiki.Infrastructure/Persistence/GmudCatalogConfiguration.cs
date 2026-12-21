using Microsoft.EntityFrameworkCore;
using RapidWiki.Domain.Entities;
using RapidWiki.Domain.Gmuds;
using RapidWiki.Domain.Enums;

namespace RapidWiki.Infrastructure.Persistence;

internal static class GmudCatalogConfiguration
{
    internal static void MapGmudCatalog(this ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<GmudCatalogOption>(entity =>
        {
            entity.ToTable("GmudCatalogOptions");
            entity.Property(item => item.Nome).HasMaxLength(GmudCatalogOption.NomeMaximo).IsRequired();
            entity.HasIndex(item => new { item.Tipo, item.Nome }).IsUnique();
            entity.HasData(AmbientesGmud.Todos.Select((nome, index) => new
            {
                Id = Guid.Parse($"4c39b6f6-5420-4e6d-b922-{index + 1:000000000000}"),
                Tipo = GmudCatalogKind.Ambiente, Nome = nome, Ativa = true,
                HaveraIndisponibilidade = false, ImpactaClientes = false
            }).ToArray());
            entity.HasData(new[]
            {
                (Nome: "Sem impacto", Indisponibilidade: false, Clientes: false),
                (Nome: "Indisponibilidade", Indisponibilidade: true, Clientes: false),
                (Nome: "Impacto aos clientes", Indisponibilidade: false, Clientes: true),
                (Nome: "Indisponibilidade e impacto aos clientes", Indisponibilidade: true, Clientes: true)
            }.Select((item, index) => new
            {
                Id = Guid.Parse($"4c39b6f6-5420-4e6d-b923-{index + 1:000000000000}"),
                Tipo = GmudCatalogKind.Impacto, item.Nome, Ativa = true,
                HaveraIndisponibilidade = item.Indisponibilidade, ImpactaClientes = item.Clientes
            }).ToArray());
        });

        modelBuilder.Entity<GmudEnvironmentSelection>(entity =>
        {
            entity.ToTable("GmudEnvironmentSelections");
            entity.HasKey(item => new { item.GmudId, item.AmbienteId });
            entity.Property(item => item.Nome).HasMaxLength(GmudCatalogOption.NomeMaximo).IsRequired();
            entity.HasOne<GmudCatalogOption>().WithMany().HasForeignKey(item => item.AmbienteId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<GmudTipoCatalogo>(entity =>
        {
            entity.ToTable("GmudTiposCatalogo");
            entity.Property(item => item.Id).ValueGeneratedNever();
            entity.Property(item => item.Nome).HasMaxLength(GmudTipoCatalogo.NomeMaximo).IsRequired().IsConcurrencyToken();
            entity.Property(item => item.Descricao).HasMaxLength(GmudTipoCatalogo.DescricaoMaxima).IsRequired().IsConcurrencyToken();
            entity.Property(item => item.Ativa).IsConcurrencyToken();
            entity.HasData(
                new { Id = TipoGmud.Normal, Nome = "Normal", Descricao = "Mudança planejada com validação prévia.", Ativa = true },
                new { Id = TipoGmud.Emergencial, Nome = "Emergencial", Descricao = "Mudança urgente com aprovação posterior.", Ativa = true });
        });

        modelBuilder.Entity<Gmud>(entity =>
        {
            entity.HasOne(item => item.TipoCatalogo).WithMany().HasForeignKey(item => item.Tipo)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasMany(item => item.DepartamentosImpactados).WithMany()
                .UsingEntity<Dictionary<string, object>>("GmudDepartamentosImpactados",
                    link => link.HasOne<Departamento>().WithMany().HasForeignKey("DepartamentoId").OnDelete(DeleteBehavior.Restrict),
                    link => link.HasOne<Gmud>().WithMany().HasForeignKey("GmudId").OnDelete(DeleteBehavior.Cascade),
                    link => link.HasKey("GmudId", "DepartamentoId"));
            entity.HasMany(item => item.AmbientesSelecionados).WithOne().HasForeignKey(item => item.GmudId);
            entity.Property(item => item.ImpactoOpcaoNome).HasMaxLength(GmudCatalogOption.NomeMaximo);
            entity.HasOne<GmudCatalogOption>().WithMany().HasForeignKey(item => item.ImpactoOpcaoId)
                .OnDelete(DeleteBehavior.Restrict);
        });
    }
}
