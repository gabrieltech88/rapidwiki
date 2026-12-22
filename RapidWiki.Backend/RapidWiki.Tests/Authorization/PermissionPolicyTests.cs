using RapidWiki.Application.Common.Authorization;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.DependencyInjection;
using RapidWiki.Api.Authentication;
using RapidWiki.Api.Collaboration;
using RapidWiki.Api.Controllers;
using RapidWiki.Api.Notifications;

namespace RapidWiki.Tests.Authorization;

public sealed class PermissionPolicyTests
{
    // Matriz de acesso por permissões de aplicação.
    private static readonly (string Verbo, string Rota, string Acesso, string? Chave)[] ExpectedEndpoints =
    [
        ("POST", "app/v1/arquivo/upload_image", "Sessao", "arquivos.enviar-imagem"),
        ("GET", "app/v1/arquivo/image/{fileName}", "Sessao", "arquivos.consultar-imagem"),
        ("POST", "app/v1/arquivo/upload_arquivo", "Sessao", "arquivos.enviar"),
        ("GET", "app/v1/arquivo/get_arquivos", "Sessao", "arquivos.listar"),
        ("GET", "app/v1/arquivo/download_arquivo/{arquivoId:guid}", "Sessao", "arquivos.baixar"),
        ("DELETE", "app/v1/arquivo/delete_arquivo/{arquivoId:guid}", "Admin", "arquivos.excluir"),
        ("POST", "app/v1/auth/sign_in", "Publico", null),
        ("GET", "app/v1/auth/me", "Sessao", "sessao.consultar"),
        ("PUT", "app/v1/auth/change_password", "Sessao", "sessao.alterar-senha"),
        ("POST", "app/v1/auth/forgot-password", "Publico", null),
        ("POST", "app/v1/auth/reset-password", "Publico", null),
        ("POST", "app/v1/auth/sign_out", "Sessao", "sessao.sair"),
        ("GET", "app/v1/auth/roles", "Admin", "administracao.listar-roles"),
        ("PUT", "app/v1/auth/roles/{id:guid}/permissions", "Admin", "administracao.editar-role"),
        ("POST", "app/v1/auth/create_role", "Admin", "administracao.criar-role"),
        ("POST", "app/v1/auth/create_user", "Admin", "administracao.criar-usuario"),
        ("GET", "app/v1/auth/password_policy", "Admin", "administracao.consultar-politica-senha"),
        ("PUT", "app/v1/auth/update_user", "Admin", "administracao.atualizar-usuario"),
        ("PUT", "app/v1/auth/update_user_status", "Admin", "administracao.alterar-status-usuario"),
        ("GET", "app/v1/auth/get_users", "Admin", "administracao.listar-usuarios"),
        ("GET", "app/v1/administracao/categorias-avisos", "Admin", Permissions.Administracao.GerenciarCategoriasAvisos),
        ("GET", "app/v1/administracao/categorias-avisos/{id:guid}", "Admin", Permissions.Administracao.GerenciarCategoriasAvisos),
        ("POST", "app/v1/administracao/categorias-avisos", "Admin", Permissions.Administracao.GerenciarCategoriasAvisos),
        ("PUT", "app/v1/administracao/categorias-avisos/{id:guid}", "Admin", Permissions.Administracao.GerenciarCategoriasAvisos),
        ("PUT", "app/v1/administracao/categorias-avisos/{id:guid}/status", "Admin", Permissions.Administracao.GerenciarCategoriasAvisos),
        ("DELETE", "app/v1/administracao/categorias-avisos/{id:guid}", "Admin", Permissions.Administracao.GerenciarCategoriasAvisos),
        ("POST", "app/v1/departamento/create_departamento", "Admin", "departamentos.criar"),
        ("GET", "app/v1/departamento/get_all_departamentos", "Sessao", "departamentos.listar"),
        ("GET", "app/v1/departamento/favoritos", "Sessao", "departamentos.listar-favoritos"),
        ("PUT", "app/v1/departamento/{id:guid}/favorito", "Sessao", "departamentos.adicionar-favorito"),
        ("DELETE", "app/v1/departamento/{id:guid}/favorito", "Sessao", "departamentos.remover-favorito"),
        ("PUT", "app/v1/departamento/update_departamento", "Admin", "departamentos.atualizar"),
        ("DELETE", "app/v1/departamento/delete_departamento/{id:guid}", "Admin", "departamentos.excluir"),
        ("GET", "app/v1/departamento/get_departamentos_para_procedimento", "Editor", "departamentos.listar-para-procedimento"),
        ("GET", "app/v1/gmud/get_gmuds", "Sessao", "gmuds.listar"),
        ("GET", "app/v1/gmud/get_gmud_by_id/{id:guid}", "Sessao", "gmuds.consultar"),
        ("GET", "app/v1/gmud/{id:guid}/pdf", "Sessao", "gmuds.exportar-pdf"),
        ("GET", "app/v1/gmud/get_usuarios", "Editor", "gmuds.listar-participantes"),
        ("GET", "app/v1/gmud/get_ambientes", "Sessao", "gmuds.listar-ambientes"),
        ("GET", "app/v1/gmud/catalogos", "Sessao", "gmuds.listar-ambientes"),
        ("POST", "app/v1/gmud/create_gmud", "Editor", "gmuds.criar"),
        ("PUT", "app/v1/gmud/update_gmud", "Editor", "gmuds.atualizar"),
        ("DELETE", "app/v1/gmud/delete_gmud/{id:guid}", "Editor", "gmuds.excluir"),
        ("POST", "app/v1/gmud/{id:guid}/enviar", "Editor", "gmuds.enviar"),
        ("POST", "app/v1/gmud/{id:guid}/aprovar", "Sessao", "gmuds.aprovar-emergencial"),
        ("POST", "app/v1/gmud/{id:guid}/cancelar", "Editor", "gmuds.cancelar"),
        ("POST", "app/v1/gmud/{id:guid}/iniciar_execucao", "Sessao", "gmuds.iniciar-execucao"),
        ("PUT", "app/v1/gmud/{id:guid}/passos/{passoId:guid}", "Sessao", "gmuds.registrar-passo"),
        ("PUT", "app/v1/gmud/{id:guid}/comunicacoes/{comunicacaoId:guid}", "Sessao", "gmuds.registrar-comunicacao"),
        ("PUT", "app/v1/gmud/{id:guid}/validacao", "Sessao", "gmuds.registrar-validacao"),
        ("POST", "app/v1/gmud/{id:guid}/encerrar_execucao", "Sessao", "gmuds.encerrar-execucao"),
        ("PUT", "app/v1/gmud/{id:guid}/avaliacao", "Sessao", "gmuds.registrar-avaliacao"),
        ("POST", "app/v1/gmud/{id:guid}/ocorrencias", "Sessao", "gmuds.registrar-ocorrencia"),
        ("GET", "app/v1/mapamental", "Sessao", "mapas-mentais.listar"),
        ("GET", "app/v1/mapamental/{id:guid}", "Sessao", "mapas-mentais.consultar"),
        ("GET", "app/v1/mapamental/{id:guid}/versoes", "Sessao", "mapas-mentais.consultar"),
        ("GET", "app/v1/mapamental/{id:guid}/versoes/{numero:long}", "Sessao", "mapas-mentais.consultar"),

        ("GET", "app/v1/mapamental/{id:guid}/pdf", "Sessao", "mapas-mentais.exportar-pdf"),
        ("GET", "app/v1/mapamental/{id:guid}/svg", "Sessao", "mapas-mentais.exportar-svg"),
        ("GET", "app/v1/mapamental/{id:guid}/edicao", "Editor", "mapas-mentais.consultar-edicao"),
        ("POST", "app/v1/mapamental", "Editor", "mapas-mentais.criar"),
        ("POST", "app/v1/mapamental/{id:guid}/revisao", "Editor", "mapas-mentais.iniciar-revisao"),
        ("PUT", "app/v1/mapamental/{id:guid}/revisao", "Editor", "mapas-mentais.atualizar-revisao"),
        ("POST", "app/v1/mapamental/{id:guid}/publicacao", "Editor", "mapas-mentais.publicar"),
        ("DELETE", "app/v1/mapamental/{id:guid}/revisao/{revisaoId:guid}", "Editor", "mapas-mentais.descartar-revisao"),
        ("DELETE", "app/v1/mapamental/{id:guid}", "Editor", "mapas-mentais.excluir"),
        ("POST", "app/v1/procedimento/create_procedimento", "Editor", "procedimentos.criar"),
        ("GET", "app/v1/procedimento/get_procedimentos", "Sessao", "procedimentos.listar"),
        ("GET", "app/v1/procedimento/get_procedimento_by_id/{id:guid}", "Sessao", "procedimentos.consultar"),
        ("GET", "app/v1/procedimento/{id:guid}/versoes", "Sessao", "procedimentos.consultar"),
        ("GET", "app/v1/procedimento/{id:guid}/versoes/{numero:long}", "Sessao", "procedimentos.consultar"),

        ("GET", "app/v1/procedimento/{id:guid}/pdf", "Sessao", "procedimentos.exportar-pdf"),
        ("GET", "app/v1/procedimento/get_procedimento_for_edit/{id:guid}", "Editor", "procedimentos.consultar-edicao"),
        ("GET", "app/v1/procedimento/get_rascunhos", "Editor", "procedimentos.listar-rascunhos"),
        ("PUT", "app/v1/procedimento/update_procedimento", "Editor", "procedimentos.atualizar"),
        ("GET", "app/v1/procedimento/{id:guid}/aprovacao", "Editor", Permissions.Procedimentos.ConsultarEdicao),
        ("POST", "app/v1/procedimento/{id:guid}/aprovacao/enviar", "Editor", Permissions.Procedimentos.Atualizar),
        ("POST", "app/v1/procedimento/{id:guid}/aprovacao/decisao", "Gestor", Permissions.Procedimentos.Aprovar),
        ("POST", "app/v1/procedimento/{id:guid}/aprovacao/publicar", "Editor", Permissions.Procedimentos.Atualizar),
        ("DELETE", "app/v1/procedimento/delete_procedimento/{id:guid}", "Editor", "procedimentos.excluir"),
        ("DELETE", "app/v1/procedimento/delete_rascunho/{id:guid}", "Editor", "procedimentos.excluir-rascunho"),
        ("HUB", "app/v1/hubs/mind-maps", "Editor", "mapas-mentais.colaborar"),
        ("HUB", "app/v1/hubs/mind-maps/negotiate", "Editor", "mapas-mentais.colaborar"),
    ];

    private static readonly (string Verbo, string Rota)[] AdminRoleEndpoints =
    [
        ("GET", "app/v1/administracao/saude-api"),
        ("GET", "app/v1/administracao/gmud/{tipo}"),
        ("POST", "app/v1/administracao/gmud/{tipo}"),
        ("PUT", "app/v1/administracao/gmud/{tipo}/{id:guid}"),
        ("PUT", "app/v1/administracao/gmud/{tipo}/{id:guid}/status"),
        ("DELETE", "app/v1/administracao/gmud/{tipo}/{id:guid}")
    ];

    private static readonly (string Verbo, string Rota)[] GmudTypeEndpoints =
    [
        ("GET", "app/v1/administracao/gmud/tipos"),
        ("PUT", "app/v1/administracao/gmud/tipos/{id}"),
        ("PUT", "app/v1/administracao/gmud/tipos/{id}/status")
    ];

    private static readonly (string Verbo, string Rota, string[] Chaves)[] NotificationEndpoints =
    [
        ("GET", "app/v1/notifications", [Permissions.Comunicacao.ConsultarNotificacoes]),
        ("PUT", "app/v1/notifications/{id:guid}/read", [Permissions.Comunicacao.MarcarNotificacoesLidas]),
        ("PUT", "app/v1/notifications/read-all", [Permissions.Comunicacao.MarcarNotificacoesLidas]),
        ("PUT", "app/v1/notifications/{id:guid}/open",
            [Permissions.Comunicacao.ConsultarNotificacoes, Permissions.Comunicacao.MarcarNotificacoesLidas]),
        ("HUB", "app/v1/hubs/notifications",
            [Permissions.Comunicacao.ConsultarNotificacoes, Permissions.Comunicacao.ReceberNotificacoes]),
        ("HUB", "app/v1/hubs/notifications/negotiate",
            [Permissions.Comunicacao.ConsultarNotificacoes, Permissions.Comunicacao.ReceberNotificacoes]),
    ];

    private static readonly (string Verbo, string Rota, string? Escrita)[] AvisoEndpoints =
    [
        ("GET", "app/v1/avisos", null),
        ("GET", "app/v1/avisos/{id:guid}", null),
        ("GET", "app/v1/avisos/opcoes", null),
        ("POST", "app/v1/avisos/{id:guid}/versoes/{versao:int:min(1)}/visualizar", null),
        ("PUT", "app/v1/avisos/{id:guid}/versoes/{versao:int:min(1)}/ciencia", Permissions.Comunicacao.ConfirmarCiencia),
        ("GET", "app/v1/avisos/{id:guid}/versoes", null),
        ("GET", "app/v1/avisos/{id:guid}/versoes/{versao:int:min(1)}/indicadores", null),
        ("GET", "app/v1/avisos/{id:guid}/destinatarios/{destinatario:guid}/historico", null),
        ("POST", "app/v1/avisos", Permissions.Comunicacao.CriarAviso),
        ("PUT", "app/v1/avisos/{id:guid}", Permissions.Comunicacao.AtualizarAviso),
        ("POST", "app/v1/avisos/{id:guid}/publicar", Permissions.Comunicacao.PublicarAviso),
        ("PUT", "app/v1/avisos/{id:guid}/fixacao", Permissions.Comunicacao.FixarAviso),
        ("DELETE", "app/v1/avisos/{id:guid}", Permissions.Comunicacao.AtualizarAviso)
    ];

    private static readonly (string Verbo, string Rota)[] ContextualEndpoints =
    [
        ("GET", "app/v1/conteudo/{tipo}/{id:guid}/visibilidade"),
        ("PUT", "app/v1/conteudo/{tipo}/{id:guid}/visibilidade"),
        ("GET", "app/v1/procedimento/{id:guid}/atividades"),
        ("GET", "app/v1/mapamental/{id:guid}/atividades")
    ];

    [Fact]
    public async Task PoliticasDeEndpointsPreservamMatrizDeAcesso()
    {
        var builder = WebApplication.CreateBuilder();
        builder.Services.AddControllers().AddApplicationPart(typeof(AuthController).Assembly);
        builder.Services.AddSignalR();
        builder.Services.AddPermissionPolicies();
        await using var app = builder.Build();
        app.MapControllers();
        app.MapHub<MindMapHub>("/app/v1/hubs/mind-maps");
        app.MapHub<NotificationHub>(NotificationHub.Path);

        var endpoints = ((IEndpointRouteBuilder)app).DataSources
            .SelectMany(source => source.Endpoints).OfType<RouteEndpoint>()
            .ToDictionary(endpoint =>
            {
                var verbo = endpoint.Metadata.GetMetadata<IHttpMethodMetadata>()?.HttpMethods.Single() ?? "HUB";
                return (verbo, endpoint.RoutePattern.RawText!.TrimStart('/'));
            });

        Assert.Equal(ExpectedEndpoints.Length + NotificationEndpoints.Length + AdminRoleEndpoints.Length +
            ContextualEndpoints.Length + AvisoEndpoints.Length + GmudTypeEndpoints.Length, endpoints.Count);
        var provider = app.Services.GetRequiredService<IAuthorizationPolicyProvider>();
        using var scope = app.Services.CreateScope();
        var authorization = scope.ServiceProvider.GetRequiredService<IAuthorizationService>();
        foreach (var (verbo, rota, acesso, chave) in ExpectedEndpoints)
        {
            var endpoint = endpoints[(verbo, rota)];
            var metadata = endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>();
            if (acesso == "Publico")
            {
                Assert.Empty(metadata);
                continue;
            }

            var atributo = Assert.Single(metadata);
            Assert.Equal(chave, atributo.Policy);
            Assert.Null(atributo.Roles);
            Assert.Null(endpoint.Metadata.GetMetadata<IAllowAnonymous>());
            var policy = Assert.IsType<AuthorizationPolicy>(await AuthorizationPolicy.CombineAsync(provider, metadata));

            Assert.False((await authorization.AuthorizeAsync(Principal("Admin", true), null, policy)).Succeeded);
            Assert.Contains(chave!, Permissions.Padrao("admin"));
            Assert.Equal(acesso == "Sessao", Permissions.Padrao("leitor").Contains(chave!));
            Assert.Equal(acesso is not ("Admin" or "Gestor"), Permissions.Padrao("editor").Contains(chave!));
            Assert.Equal(acesso != "Admin", Permissions.Padrao("gestor").Contains(chave!));
        }

        foreach (var (verbo, rota) in GmudTypeEndpoints)
        {
            var endpoint = endpoints[(verbo, rota)];
            var metadata = endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>();
            Assert.Equal(2, metadata.Count);
            Assert.Contains(metadata, item => item.Roles == Roles.Admin);
            Assert.Contains(metadata, item => item.Policy == Permissions.Administracao.GerenciarTiposGmud);
            Assert.DoesNotContain(Permissions.Administracao.GerenciarTiposGmud, Permissions.Padrao("gestor"));
            Assert.Contains(Permissions.Administracao.GerenciarTiposGmud, Permissions.Padrao("admin"));
        }

        foreach (var (verbo, rota) in AdminRoleEndpoints)
        {
            var endpoint = endpoints[(verbo, rota)];
            var metadata = endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>();
            Assert.Equal("Admin", Assert.Single(metadata).Roles);
            Assert.Null(endpoint.Metadata.GetMetadata<IAllowAnonymous>());
            var policy = Assert.IsType<AuthorizationPolicy>(await AuthorizationPolicy.CombineAsync(provider, metadata));
            Assert.True((await authorization.AuthorizeAsync(Principal("Admin", true), null, policy)).Succeeded);
            Assert.False((await authorization.AuthorizeAsync(Principal("Editor", true), null, policy)).Succeeded);
        }

        foreach (var rota in ContextualEndpoints)
        {
            var endpoint = endpoints[rota];
            var metadata = endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>();
            Assert.Single(metadata);
            Assert.Null(endpoint.Metadata.GetMetadata<IAllowAnonymous>());
            var policy = Assert.IsType<AuthorizationPolicy>(await AuthorizationPolicy.CombineAsync(provider, metadata));
            Assert.False((await authorization.AuthorizeAsync(Principal(null, false), null, policy)).Succeeded);
        }

        foreach (var (verbo, rota, escrita) in AvisoEndpoints)
        {
            var endpoint = endpoints[(verbo, rota)];
            var metadata = endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>();
            string[] chaves = escrita is null ? [Permissions.Comunicacao.ConsultarAvisos] :
                [Permissions.Comunicacao.ConsultarAvisos, escrita];
            Assert.Equal(chaves.Order(), metadata.Select(attribute => attribute.Policy).Order());
            Assert.Null(endpoint.Metadata.GetMetadata<IAllowAnonymous>());
            var policy = Assert.IsType<AuthorizationPolicy>(await AuthorizationPolicy.CombineAsync(provider, metadata));
            Assert.False((await authorization.AuthorizeAsync(Principal(null, false), null, policy)).Succeeded);
            Assert.All(chaves, chave => Assert.Contains(chave, Permissions.Padrao("gestor")));
        }

        foreach (var (verbo, rota, chaves) in NotificationEndpoints)
        {
            var endpoint = endpoints[(verbo, rota)];
            var metadata = endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>();
            Assert.Equal(chaves.Order(), metadata.Select(attribute => attribute.Policy).Order());
            Assert.Null(endpoint.Metadata.GetMetadata<IAllowAnonymous>());
            var policy = Assert.IsType<AuthorizationPolicy>(await AuthorizationPolicy.CombineAsync(provider, metadata));
            Assert.False((await authorization.AuthorizeAsync(Principal("Admin", true), null, policy)).Succeeded);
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
            Permissions.Administracao.ConsultarAuditoria,
        };

        foreach (var chave in reservadas)
        {
            var resultado = await authorization.AuthorizeAsync(Principal("Admin", true), null, chave);
            Assert.False(resultado.Succeeded, chave);
        }
    }

    private static ClaimsPrincipal Principal(string? perfil, bool autenticado) =>
        new(new ClaimsIdentity(perfil is null ? [] : [new Claim(ClaimTypes.Role, perfil)],
            autenticado ? "Teste" : null));
}
