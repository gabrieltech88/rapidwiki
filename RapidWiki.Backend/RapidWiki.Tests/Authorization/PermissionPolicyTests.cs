using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.DependencyInjection;
using RapidWiki.Api.Authentication;
using RapidWiki.Api.Collaboration;
using RapidWiki.Api.Controllers;

namespace RapidWiki.Tests.Authorization;

public sealed class PermissionPolicyTests
{
    // Matriz de acesso observada antes da introdução do catálogo.
    private static readonly (string Verbo, string Rota, string Acesso)[] LegacyEndpoints =
    [
        ("POST", "app/v1/arquivo/upload_image", "Sessao"),
        ("GET", "app/v1/arquivo/image/{fileName}", "Sessao"),
        ("POST", "app/v1/arquivo/upload_arquivo", "Sessao"),
        ("GET", "app/v1/arquivo/get_arquivos", "Sessao"),
        ("GET", "app/v1/arquivo/download_arquivo/{arquivoId:guid}", "Sessao"),
        ("DELETE", "app/v1/arquivo/delete_arquivo/{arquivoId:guid}", "Admin"),
        ("POST", "app/v1/auth/sign_in", "Publico"),
        ("GET", "app/v1/auth/me", "Sessao"),
        ("PUT", "app/v1/auth/change_password", "Sessao"),
        ("POST", "app/v1/auth/forgot-password", "Publico"),
        ("POST", "app/v1/auth/reset-password", "Publico"),
        ("POST", "app/v1/auth/sign_out", "Sessao"),
        ("POST", "app/v1/auth/create_role", "Admin"),
        ("POST", "app/v1/auth/create_user", "Admin"),
        ("GET", "app/v1/auth/password_policy", "Admin"),
        ("PUT", "app/v1/auth/update_user", "Admin"),
        ("PUT", "app/v1/auth/update_user_status", "Admin"),
        ("GET", "app/v1/auth/get_users", "Admin"),
        ("POST", "app/v1/departamento/create_departamento", "Admin"),
        ("GET", "app/v1/departamento/get_all_departamentos", "Sessao"),
        ("GET", "app/v1/departamento/favoritos", "Sessao"),
        ("PUT", "app/v1/departamento/{id:guid}/favorito", "Sessao"),
        ("DELETE", "app/v1/departamento/{id:guid}/favorito", "Sessao"),
        ("PUT", "app/v1/departamento/update_departamento", "Admin"),
        ("DELETE", "app/v1/departamento/delete_departamento/{id:guid}", "Admin"),
        ("GET", "app/v1/departamento/get_departamentos_para_procedimento", "Editor"),
        ("GET", "app/v1/gmud/get_gmuds", "Sessao"),
        ("GET", "app/v1/gmud/get_gmud_by_id/{id:guid}", "Sessao"),
        ("GET", "app/v1/gmud/{id:guid}/pdf", "Sessao"),
        ("GET", "app/v1/gmud/get_usuarios", "Editor"),
        ("GET", "app/v1/gmud/get_ambientes", "Sessao"),
        ("POST", "app/v1/gmud/create_gmud", "Editor"),
        ("PUT", "app/v1/gmud/update_gmud", "Editor"),
        ("DELETE", "app/v1/gmud/delete_gmud/{id:guid}", "Editor"),
        ("POST", "app/v1/gmud/{id:guid}/enviar", "Editor"),
        ("POST", "app/v1/gmud/{id:guid}/aprovar", "Sessao"),
        ("POST", "app/v1/gmud/{id:guid}/cancelar", "Editor"),
        ("POST", "app/v1/gmud/{id:guid}/iniciar_execucao", "Sessao"),
        ("PUT", "app/v1/gmud/{id:guid}/passos/{passoId:guid}", "Sessao"),
        ("PUT", "app/v1/gmud/{id:guid}/comunicacoes/{comunicacaoId:guid}", "Sessao"),
        ("PUT", "app/v1/gmud/{id:guid}/validacao", "Sessao"),
        ("POST", "app/v1/gmud/{id:guid}/encerrar_execucao", "Sessao"),
        ("PUT", "app/v1/gmud/{id:guid}/avaliacao", "Sessao"),
        ("POST", "app/v1/gmud/{id:guid}/ocorrencias", "Sessao"),
        ("GET", "app/v1/mapamental", "Sessao"),
        ("GET", "app/v1/mapamental/{id:guid}", "Sessao"),
        ("GET", "app/v1/mapamental/{id:guid}/pdf", "Sessao"),
        ("GET", "app/v1/mapamental/{id:guid}/svg", "Sessao"),
        ("GET", "app/v1/mapamental/{id:guid}/edicao", "Editor"),
        ("POST", "app/v1/mapamental", "Editor"),
        ("POST", "app/v1/mapamental/{id:guid}/revisao", "Editor"),
        ("PUT", "app/v1/mapamental/{id:guid}/revisao", "Editor"),
        ("POST", "app/v1/mapamental/{id:guid}/publicacao", "Editor"),
        ("DELETE", "app/v1/mapamental/{id:guid}/revisao/{revisaoId:guid}", "Editor"),
        ("DELETE", "app/v1/mapamental/{id:guid}", "Editor"),
        ("POST", "app/v1/procedimento/create_procedimento", "Editor"),
        ("GET", "app/v1/procedimento/get_procedimentos", "Sessao"),
        ("GET", "app/v1/procedimento/get_procedimento_by_id/{id:guid}", "Sessao"),
        ("GET", "app/v1/procedimento/{id:guid}/pdf", "Sessao"),
        ("GET", "app/v1/procedimento/get_procedimento_for_edit/{id:guid}", "Editor"),
        ("GET", "app/v1/procedimento/get_rascunhos", "Editor"),
        ("PUT", "app/v1/procedimento/update_procedimento", "Editor"),
        ("DELETE", "app/v1/procedimento/delete_procedimento/{id:guid}", "Editor"),
        ("DELETE", "app/v1/procedimento/delete_rascunho/{id:guid}", "Editor"),
        ("HUB", "app/v1/hubs/mind-maps", "Editor"),
        ("HUB", "app/v1/hubs/mind-maps/negotiate", "Editor"),
    ];

    [Fact]
    public async Task PoliticasDeEndpointsPreservamMatrizLegada()
    {
        var builder = WebApplication.CreateBuilder();
        builder.Services.AddControllers().AddApplicationPart(typeof(AuthController).Assembly);
        builder.Services.AddSignalR();
        builder.Services.AddPermissionPolicies();
        await using var app = builder.Build();
        app.MapControllers();
        app.MapHub<MindMapHub>("/app/v1/hubs/mind-maps");

        var endpoints = ((IEndpointRouteBuilder)app).DataSources
            .SelectMany(source => source.Endpoints).OfType<RouteEndpoint>()
            .ToDictionary(endpoint =>
            {
                var verbo = endpoint.Metadata.GetMetadata<IHttpMethodMetadata>()?.HttpMethods.Single() ?? "HUB";
                return (verbo, endpoint.RoutePattern.RawText!.TrimStart('/'));
            });

        Assert.Equal(LegacyEndpoints.Length, endpoints.Count);
        var provider = app.Services.GetRequiredService<IAuthorizationPolicyProvider>();
        using var scope = app.Services.CreateScope();
        var authorization = scope.ServiceProvider.GetRequiredService<IAuthorizationService>();
        foreach (var (verbo, rota, acesso) in LegacyEndpoints)
        {
            var endpoint = endpoints[(verbo, rota)];
            var metadata = endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>();
            if (acesso == "Publico")
            {
                Assert.Empty(metadata);
                continue;
            }

            var atributo = Assert.Single(metadata);
            Assert.False(string.IsNullOrEmpty(atributo.Policy));
            Assert.Null(atributo.Roles);
            Assert.Null(endpoint.Metadata.GetMetadata<IAllowAnonymous>());
            var policy = Assert.IsType<AuthorizationPolicy>(await AuthorizationPolicy.CombineAsync(provider, metadata));

            foreach (var (perfil, autenticado) in Perfis())
            {
                var esperado = autenticado && (acesso == "Sessao" || perfil == "Admin" ||
                    (acesso == "Editor" && perfil == "Editor"));
                var resultado = await authorization.AuthorizeAsync(Principal(perfil, autenticado), null, policy);
                Assert.True(esperado == resultado.Succeeded,
                    $"{verbo} {rota} ({perfil ?? "sem perfil"}, autenticado={autenticado}): esperado {esperado}.");
            }
        }
    }

    [Fact]
    public async Task PermissoesReservadasNegamAteParaAdministrador()
    {
        using var services = new ServiceCollection().AddLogging().AddPermissionPolicies().BuildServiceProvider();
        using var scope = services.CreateScope();
        var authorization = scope.ServiceProvider.GetRequiredService<IAuthorizationService>();
        var reservadas = new[]
        {
            Permissions.Comunicacao.ConsultarAvisos,
            Permissions.Comunicacao.CriarAviso,
            Permissions.Comunicacao.AtualizarAviso,
            Permissions.Comunicacao.PublicarAviso,
            Permissions.Comunicacao.AgendarAviso,
            Permissions.Comunicacao.FixarAviso,
            Permissions.Comunicacao.ConfirmarCiencia,
            Permissions.Comunicacao.ConsultarIndicadoresCiencia,
            Permissions.Comunicacao.ConsultarVersoesAviso,
            Permissions.Comunicacao.ConsultarNotificacoes,
            Permissions.Comunicacao.MarcarNotificacoesLidas,
            Permissions.Comunicacao.ReceberNotificacoes,
            Permissions.Administracao.GerenciarCategoriasAvisos,
            Permissions.Administracao.GerenciarTiposGmud,
            Permissions.Administracao.GerenciarAmbientesGmud,
            Permissions.Administracao.GerenciarImpactosGmud,
            Permissions.Administracao.ConsultarAuditoria,
        };

        foreach (var chave in reservadas)
        {
            var resultado = await authorization.AuthorizeAsync(Principal("Admin", true), null, chave);
            Assert.False(resultado.Succeeded, chave);
        }
    }

    private static (string? Perfil, bool Autenticado)[] Perfis() =>
        [(null, false), (null, true), ("User", true), ("Editor", true), ("Admin", true)];

    private static ClaimsPrincipal Principal(string? perfil, bool autenticado) =>
        new(new ClaimsIdentity(perfil is null ? [] : [new Claim(ClaimTypes.Role, perfil)],
            autenticado ? "Teste" : null));
}
