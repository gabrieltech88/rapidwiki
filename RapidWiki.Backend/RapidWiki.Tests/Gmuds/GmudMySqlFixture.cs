using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using MySqlConnector;
using RapidWiki.Domain.Entities;
using RapidWiki.Infrastructure.Persistence;
using static RapidWiki.Tests.Gmuds.GmudFixture;

namespace RapidWiki.Tests.Gmuds;

public sealed class MySqlGmudFactAttribute : FactAttribute
{
    public MySqlGmudFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(GmudMySqlFixture.Configuracao)))
            Skip = $"Configure {GmudMySqlFixture.Configuracao} para executar este teste em MySQL local.";
    }
}

public sealed class GmudMySqlFixture : IAsyncLifetime
{
    public const string Configuracao = "RAPIDWIKI_GMUD_TEST_MYSQL";

    private string? _conexaoTeste;
    private ServerVersion? _versaoMySql;

    public RapidWikiDbContext AbrirContexto(DbCommandInterceptor? interceptor = null)
    {
        var options = new DbContextOptionsBuilder<RapidWikiDbContext>();
        Configurar(options);
        if (interceptor is not null)
            options.AddInterceptors(interceptor);
        return new RapidWikiDbContext(options.Options);
    }

    public void Configurar(DbContextOptionsBuilder options) =>
        options.UseMySql(_conexaoTeste!, _versaoMySql!);

    public Task InitializeAsync() => InicializarAsync();

    public async Task InicializarAsync(string? migration = null)
    {
        var conexao = Environment.GetEnvironmentVariable(Configuracao);
        if (string.IsNullOrWhiteSpace(conexao))
            return;

        var builder = new MySqlConnectionStringBuilder(conexao);
        if (builder.Server is not ("127.0.0.1" or "localhost" or "::1"))
            throw new InvalidOperationException("Os testes da GMUD exigem MySQL em loopback.");

        builder.Database = string.Empty;
        builder.Pooling = false;
        // O Pomelo acrescenta um sufixo ao nome do schema para adquirir o lock das migrations.
        var identificador = Guid.NewGuid().ToString("N")[..20];
        var nomeBanco = $"rapidwiki_gmud_test_{identificador}";
        await using (var servidor = new MySqlConnection(builder.ConnectionString))
        {
            await servidor.OpenAsync();
            _versaoMySql = ServerVersion.Parse(servidor.ServerVersion);
            await using var criarBanco = new MySqlCommand($"CREATE DATABASE {nomeBanco}", servidor);
            await criarBanco.ExecuteNonQueryAsync();
        }

        builder.Database = nomeBanco;
        _conexaoTeste = builder.ConnectionString;

        await using var db = AbrirContexto();
        await db.GetService<IMigrator>().MigrateAsync(migration);

        var gerente = new Usuario(Gerente, "Gerente de teste");
        gerente.DefinirGerente(true);
        db.Usuarios.AddRange(gerente, new Usuario(Solicitante, "Solicitante"),
            new Usuario(ResponsavelTecnico, "Responsável técnico"), new Usuario(Executor, "Executor"),
            new Usuario(ValidadorA, "Validador A"), new Usuario(ValidadorB, "Validador B"));
        await db.SaveChangesAsync();
    }

    public async Task DisposeAsync()
    {
        if (_conexaoTeste is null)
            return;

        await using var db = AbrirContexto();
        await db.Database.EnsureDeletedAsync();
    }
}
