using Microsoft.EntityFrameworkCore;
using RapidWiki.Domain.Entities;

namespace RapidWiki.Infrastructure.Avisos;

internal static class AvisoPersistence
{
    internal static void MapAvisos(this ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Aviso>(entity =>
        {
            entity.ToTable("Avisos");
            entity.Property(item => item.Titulo).HasMaxLength(200);
            entity.Property(item => item.CategoriaPublicada).HasMaxLength(CategoriaAviso.TamanhoMaximoNome);
            entity.Property(item => item.FalhaAgendamento).HasMaxLength(250);
            entity.HasOne(item => item.Categoria).WithMany().HasForeignKey(item => item.CategoriaId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasMany(item => item.Destinatarios).WithOne().HasForeignKey(item => item.AvisoId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasIndex(item => item.AgendadoPara);
            entity.HasIndex(item => item.PublicadoEm);
            entity.HasIndex(item => item.AutorId);
        });
        modelBuilder.Entity<DestinatarioAviso>(entity =>
        {
            entity.ToTable("AvisoDestinatarios");
            entity.HasKey(item => new { item.AvisoId, item.UsuarioId });
            entity.HasIndex(item => item.UsuarioId);
        });
    }
}
