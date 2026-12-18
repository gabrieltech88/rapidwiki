using Microsoft.EntityFrameworkCore;
using RapidWiki.Domain.Entities;
using RapidWiki.Application.Avisos;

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
            entity.HasMany(item => item.Versoes).WithOne().HasForeignKey(item => item.AvisoId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasIndex(item => item.AgendadoPara);
            entity.HasIndex(item => item.PublicadoEm);
            entity.HasIndex(item => item.AutorId);
        });
        modelBuilder.Entity<VersaoAviso>(entity =>
        {
            entity.ToTable("AvisoVersoes");
            entity.HasKey(item => new { item.AvisoId, item.Numero });
            entity.Property(item => item.Titulo).HasMaxLength(200);
        });
        modelBuilder.Entity<CienciaAviso>(entity =>
        {
            entity.ToTable("AvisoCiencias");
            entity.HasKey(item => new { item.AvisoId, item.Versao, item.UsuarioId });
            entity.HasOne<VersaoAviso>().WithMany().HasForeignKey(item => new { item.AvisoId, item.Versao });
            entity.HasOne<DestinatarioAviso>().WithMany().HasForeignKey(item => new { item.AvisoId, item.UsuarioId });
            entity.Property(item => item.VisualizacaoIp).HasMaxLength(OrigemCiencia.MaxIp);
            entity.Property(item => item.ConfirmacaoIp).HasMaxLength(OrigemCiencia.MaxIp);
            entity.Property(item => item.VisualizacaoUserAgent).HasMaxLength(OrigemCiencia.MaxUserAgent);
            entity.Property(item => item.ConfirmacaoUserAgent).HasMaxLength(OrigemCiencia.MaxUserAgent);
            entity.HasIndex(item => item.VisualizadaEm);
            entity.HasIndex(item => item.ConfirmadaEm);
        });
        modelBuilder.Entity<DestinatarioAviso>(entity =>
        {
            entity.ToTable("AvisoDestinatarios");
            entity.HasKey(item => new { item.AvisoId, item.UsuarioId });
            entity.HasIndex(item => item.UsuarioId);
        });
    }
}
