using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using RapidWiki.Application.Interfaces;
using RapidWiki.Domain.Entities;
using RapidWiki.Infrastructure.Communication;
using RapidWiki.Infrastructure.Avisos;
using RapidWiki.Infrastructure.Services;

namespace RapidWiki.Infrastructure.Persistence;

public partial class RapidWikiDbContext : IdentityDbContext<IdentityUser<Guid>, IdentityRole<Guid>, Guid>
{
    private readonly ICurrentUser? _currentUser;

    public RapidWikiDbContext(DbContextOptions<RapidWikiDbContext> options, ICurrentUser? currentUser = null) : base(options)
    {
        _currentUser = currentUser;
    }

    public DbSet<Departamento> Departamentos { get; set; }
    public DbSet<DepartamentoFavorito> DepartamentosFavoritos { get; set; }
    public DbSet<Usuario> Usuarios { get; set; }
    public DbSet<Procedimento> Procedimentos { get; set; }
    public DbSet<ProcedimentoRascunho> ProcedimentosRascunhos { get; set; }
    public DbSet<Arquivo> Arquivos { get; set; }
    public DbSet<Gmud> Gmuds { get; set; }
    public DbSet<CategoriaAviso> CategoriasAvisos { get; set; }

    public DbSet<MapaMental> MapasMentais { get; set; }
    public DbSet<MapaMentalRascunho> MapasMentaisRascunhos { get; set; }

    public DbSet<MapaMentalOperacao> MapasMentaisOperacoes { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        MapearVersoes(modelBuilder);
        MapearAtividades(modelBuilder);

        modelBuilder.MapCommunication();
        modelBuilder.MapAvisos();
        modelBuilder.MapGmudCatalog();
        modelBuilder.Entity<RegistroAuditoriaAdministrativa>(RegistroAuditoriaAdministrativa.Configurar);

        foreach (var tipo in new[] { typeof(Departamento), typeof(CategoriaAviso), typeof(GmudCatalogOption) })
            modelBuilder.Entity(tipo).Property<Guid?>(VersaoAdministrativa).IsConcurrencyToken();
        modelBuilder.Entity<RevokedNotificationSession>(entity =>
        {
            entity.ToTable("NotificationSessionRevocations");
            entity.HasIndex(session => session.ExpiresAt);
        });
        foreach (var tipo in new[] { typeof(Procedimento), typeof(MapaMental), typeof(Arquivo) })
        {
            modelBuilder.Entity(tipo).Property<int>(nameof(IConteudoDepartamental.NivelMinimo)).IsConcurrencyToken();
            modelBuilder.Entity(tipo).Property<int>(nameof(IConteudoDepartamental.NivelRestricao)).IsConcurrencyToken();
            modelBuilder.Entity(tipo).Property<Guid?>(nameof(IConteudoDepartamental.RestritoPorId)).IsConcurrencyToken();
        }

        modelBuilder.Entity<ImagemProcedimento>(imagem =>
        {
            imagem.HasKey(m => m.Nome);
            imagem.Property(m => m.Nome).HasMaxLength(40);
            imagem.Property(m => m.ProcedimentoId).IsConcurrencyToken();
        });

        modelBuilder.ApplyConfiguration(new RoleConfiguration());
        modelBuilder.ApplyConfiguration(new MapaMentalConfiguration());
        modelBuilder.ApplyConfiguration(new MapaMentalRascunhoConfiguration());
        modelBuilder.Entity<MapaMentalOperacao>(operacao =>
        {
            operacao.HasKey(o => new { o.MapaMentalId, o.RevisaoId, o.Id });
            operacao.Property(o => o.Assinatura).HasMaxLength(64);
            operacao.HasIndex(o => new { o.MapaMentalId, o.RevisaoId, o.Versao }).IsUnique();
            operacao.HasOne<MapaMental>().WithMany().HasForeignKey(o => o.MapaMentalId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Departamento>()
            .HasIndex(d => d.Nome)
            .IsUnique();

        modelBuilder.Entity<DepartamentoFavorito>(favorito =>
        {
            favorito.HasKey(f => new { f.UsuarioId, f.DepartamentoId });

            favorito.HasOne<Usuario>()
                .WithMany()
                .HasForeignKey(f => f.UsuarioId)
                .OnDelete(DeleteBehavior.Cascade);

            favorito.HasOne<Departamento>()
                .WithMany()
                .HasForeignKey(f => f.DepartamentoId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        // Usuario <-> Departamento
        modelBuilder.Entity<Usuario>()
            .HasMany(u => u.Departamentos)
            .WithMany(d => d.Usuarios)
            .UsingEntity<Dictionary<string, object>>(EntidadeVinculoDepartamento, j => j.ToTable("UsuarioDepartamentos"));


        // Procedimento <-> Departamento
        modelBuilder.Entity<Procedimento>()
            .HasMany(p => p.Departamentos)
            .WithMany(d => d.Procedimentos)
            .UsingEntity(j => j.ToTable("ProcedimentoDepartamentos"));


        modelBuilder.Entity<Procedimento>().Property(p => p.Versao).IsConcurrencyToken();

        modelBuilder.Entity<ProcedimentoAprovacao>(aprovacao =>
        {
            aprovacao.HasIndex(a => new { a.ProcedimentoId, a.Versao }).IsUnique();
            aprovacao.Property(a => a.Parecer).HasMaxLength(2000);
            aprovacao.HasOne<Procedimento>().WithMany().HasForeignKey(a => a.ProcedimentoId)
                .OnDelete(DeleteBehavior.Cascade);
            aprovacao.HasMany(a => a.Aprovacoes).WithOne().HasForeignKey("ProcedimentoAprovacaoId").IsRequired()
                .OnDelete(DeleteBehavior.Cascade);
        });
        modelBuilder.Entity<ProcedimentoAprovacaoDepartamento>(decisao =>
        {
            decisao.Property(d => d.Id).ValueGeneratedNever();
            decisao.Property(d => d.Selo).HasMaxLength(256);
        });

        // Procedimento -> Autor (Usuario)
        modelBuilder.Entity<Procedimento>()
            .HasOne(p => p.Autor)
            .WithMany(u => u.Procedimentos)
            .HasForeignKey(p => p.AutorId)
            .OnDelete(DeleteBehavior.Restrict);

        // Arquivo <-> Departamento
        modelBuilder.Entity<Arquivo>()
            .HasMany(a => a.Departamentos)
            .WithMany(d => d.Arquivos)
            .UsingEntity(j => j.ToTable("ArquivosDepartamentos"));

        modelBuilder.Entity<CategoriaAviso>(categoria =>
        {
            categoria.Property(c => c.Id).ValueGeneratedNever();
            categoria.Property(c => c.Nome).HasMaxLength(CategoriaAviso.TamanhoMaximoNome)
                .UseCollation("utf8mb4_unicode_ci").IsConcurrencyToken();
            categoria.Property(c => c.Ativa).IsConcurrencyToken();
            categoria.HasIndex(c => c.Nome).IsUnique();
        });

        ConfigurarGmud(modelBuilder);
    }

    private static void ConfigurarGmud(ModelBuilder modelBuilder)
    {
        // Os IDs são gerados pelo domínio. ValueGeneratedNever faz o EF inserir as linhas filhas
        // novas adicionadas às coleções de uma GMUD já rastreada.
        modelBuilder.Entity<Gmud>(gmud =>
        {
            gmud.Property(g => g.Id).ValueGeneratedNever();
            gmud.Property(g => g.Versao).IsConcurrencyToken();
            gmud.Property(g => g.Codigo).HasMaxLength(20);
            gmud.HasIndex(g => g.Codigo).IsUnique();
            gmud.Property(g => g.Titulo).HasMaxLength(Gmud.TituloTamanhoMaximo).IsRequired();
            gmud.Property(g => g.BackupResponsavel).HasMaxLength(Gmud.TextoCurtoTamanhoMaximo);
            gmud.HasIndex(g => g.Status);
            gmud.HasIndex(g => g.InicioPrevisto);

            gmud.Ignore(g => g.PassosExecucao);
            gmud.Ignore(g => g.AprovacaoPendente);

            gmud.HasOne(g => g.Solicitante).WithMany().HasForeignKey(g => g.SolicitanteId).OnDelete(DeleteBehavior.Restrict);
            gmud.HasOne(g => g.ResponsavelTecnico).WithMany().HasForeignKey(g => g.ResponsavelTecnicoId).OnDelete(DeleteBehavior.Restrict);
            gmud.HasOne(g => g.Aprovador).WithMany().HasForeignKey(g => g.AprovadorId).OnDelete(DeleteBehavior.Restrict);

            gmud.HasMany(g => g.Executores).WithOne().HasForeignKey(e => e.GmudId).OnDelete(DeleteBehavior.Cascade);
            gmud.HasMany(g => g.Validadores).WithOne().HasForeignKey(v => v.GmudId).OnDelete(DeleteBehavior.Cascade);
            gmud.HasMany(g => g.GestoresEnvolvidos).WithOne().HasForeignKey(g => g.GmudId).OnDelete(DeleteBehavior.Cascade);
            gmud.HasMany(g => g.Passos).WithOne().HasForeignKey(p => p.GmudId).OnDelete(DeleteBehavior.Cascade);
            gmud.HasMany(g => g.Comunicacoes).WithOne().HasForeignKey(c => c.GmudId).OnDelete(DeleteBehavior.Cascade);
            gmud.HasMany(g => g.Historico).WithOne().HasForeignKey(h => h.GmudId).OnDelete(DeleteBehavior.Cascade);
            gmud.HasMany(g => g.Ocorrencias).WithOne().HasForeignKey(o => o.GmudId).OnDelete(DeleteBehavior.Cascade);
            gmud.HasOne(g => g.GmudOrigem).WithMany(g => g.Correcoes).HasForeignKey(g => g.GmudOrigemId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<GmudSequencia>(sequencia =>
        {
            sequencia.ToTable("GmudSequencias");
            sequencia.HasKey(s => s.Ano);
            sequencia.Property(s => s.Ano).ValueGeneratedNever();
        });

        modelBuilder.Entity<GmudExecutor>(executor =>
        {
            executor.ToTable("GmudExecutores");
            executor.Property(e => e.Id).ValueGeneratedNever();
            executor.HasOne(e => e.Usuario).WithMany().HasForeignKey(e => e.UsuarioId).OnDelete(DeleteBehavior.Restrict);
            executor.HasIndex(e => new { e.GmudId, e.UsuarioId }).IsUnique();
        });

        modelBuilder.Entity<GmudValidador>(validador =>
        {
            validador.ToTable("GmudValidadores");
            validador.Property(v => v.Id).ValueGeneratedNever();
            validador.HasOne(v => v.Usuario).WithMany().HasForeignKey(v => v.UsuarioId).OnDelete(DeleteBehavior.Restrict);
            validador.HasIndex(v => new { v.GmudId, v.UsuarioId }).IsUnique();
        });

        modelBuilder.Entity<GmudGestorEnvolvido>(gestor =>
        {
            gestor.ToTable("GmudGestoresEnvolvidos");
            gestor.Property(g => g.Id).ValueGeneratedNever();
            gestor.HasOne(g => g.Usuario).WithMany().HasForeignKey(g => g.UsuarioId).OnDelete(DeleteBehavior.Restrict);
            gestor.HasIndex(g => new { g.GmudId, g.UsuarioId }).IsUnique();
        });

        modelBuilder.Entity<GmudPasso>(passo =>
        {
            passo.ToTable("GmudPassos");
            passo.Property(p => p.Id).ValueGeneratedNever();
            passo.Property(p => p.Responsavel).HasMaxLength(Gmud.TextoCurtoTamanhoMaximo);
            passo.HasOne(p => p.ExecutadoPor).WithMany().HasForeignKey(p => p.ExecutadoPorId).OnDelete(DeleteBehavior.Restrict);
            passo.HasOne(p => p.ResponsavelUsuario).WithMany().HasForeignKey(p => p.ResponsavelUsuarioId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<GmudComunicacao>(comunicacao =>
        {
            comunicacao.ToTable("GmudComunicacoes");
            comunicacao.Property(c => c.Id).ValueGeneratedNever();
            comunicacao.Property(c => c.Parte).HasMaxLength(Gmud.TextoCurtoTamanhoMaximo);
            comunicacao.Property(c => c.Contato).HasMaxLength(Gmud.TextoCurtoTamanhoMaximo);
            comunicacao.HasOne(c => c.EnviadaPor).WithMany().HasForeignKey(c => c.EnviadaPorId).OnDelete(DeleteBehavior.Restrict);
            comunicacao.HasOne(c => c.Usuario).WithMany().HasForeignKey(c => c.UsuarioId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<GmudHistorico>(historico =>
        {
            historico.ToTable("GmudHistorico");
            historico.Property(h => h.Id).ValueGeneratedNever();
            historico.HasOne(h => h.Usuario).WithMany().HasForeignKey(h => h.UsuarioId).OnDelete(DeleteBehavior.Restrict);
            historico.HasIndex(h => new { h.GmudId, h.Data });
        });

        modelBuilder.Entity<GmudOcorrencia>(ocorrencia =>
        {
            ocorrencia.ToTable("GmudOcorrencias");
            ocorrencia.Property(o => o.Id).ValueGeneratedNever();
            ocorrencia.HasOne(o => o.Departamento).WithMany().HasForeignKey(o => o.DepartamentoId).OnDelete(DeleteBehavior.Restrict);
            ocorrencia.HasOne(o => o.RegistradaPor).WithMany().HasForeignKey(o => o.RegistradaPorId).OnDelete(DeleteBehavior.Restrict);
        });

        // As datas da GMUD são gravadas em UTC. Na leitura, o MySQL devolve DateTime sem fuso:
        // o conversor marca o valor como UTC para a API serializá-lo com "Z".
        var utc = new ValueConverter<DateTime, DateTime>(
            valor => valor.Kind == DateTimeKind.Local ? valor.ToUniversalTime() : valor,
            valor => DateTime.SpecifyKind(valor, DateTimeKind.Utc));

        var utcNulo = new ValueConverter<DateTime?, DateTime?>(
            valor => valor.HasValue && valor.Value.Kind == DateTimeKind.Local ? valor.Value.ToUniversalTime() : valor,
            valor => valor.HasValue ? DateTime.SpecifyKind(valor.Value, DateTimeKind.Utc) : valor);

        Type[] entidadesGmud = [typeof(Gmud), typeof(GmudExecutor), typeof(GmudValidador), typeof(GmudGestorEnvolvido), typeof(GmudPasso), typeof(GmudComunicacao), typeof(GmudHistorico), typeof(GmudOcorrencia)];

        foreach (var tipo in entidadesGmud)
        {
            foreach (var propriedade in modelBuilder.Entity(tipo).Metadata.GetProperties())
            {
                if (propriedade.ClrType == typeof(DateTime))
                {
                    propriedade.SetValueConverter(utc);
                }
                else if (propriedade.ClrType == typeof(DateTime?))
                {
                    propriedade.SetValueConverter(utcNulo);
                }
            }
        }
    }
}
