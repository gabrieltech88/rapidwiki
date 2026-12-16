using Microsoft.AspNetCore.Authorization;
using RapidWiki.Application.Common.Authorization;

namespace RapidWiki.Api.Authentication;

public static class Permissions
{
    public static class Arquivos
    {
        public const string EnviarImagem = "arquivos.enviar-imagem";
        public const string ConsultarImagem = "arquivos.consultar-imagem";
        public const string Enviar = "arquivos.enviar";
        public const string Listar = "arquivos.listar";
        public const string Baixar = "arquivos.baixar";
        public const string Excluir = "arquivos.excluir";
    }

    public static class Sessao
    {
        public const string Consultar = "sessao.consultar";
        public const string AlterarSenha = "sessao.alterar-senha";
        public const string Sair = "sessao.sair";
    }

    public static class Administracao
    {
        public const string CriarRole = "administracao.criar-role";
        public const string CriarUsuario = "administracao.criar-usuario";
        public const string ConsultarPoliticaSenha = "administracao.consultar-politica-senha";
        public const string AtualizarUsuario = "administracao.atualizar-usuario";
        public const string AlterarStatusUsuario = "administracao.alterar-status-usuario";
        public const string ListarUsuarios = "administracao.listar-usuarios";
        public const string GerenciarCategoriasAvisos = "administracao.gerenciar-categorias-avisos";
        public const string GerenciarTiposGmud = "administracao.gerenciar-tipos-gmud";
        public const string GerenciarAmbientesGmud = "administracao.gerenciar-ambientes-gmud";
        public const string GerenciarImpactosGmud = "administracao.gerenciar-impactos-gmud";
        public const string ConsultarAuditoria = "administracao.consultar-auditoria";
    }

    public static class Departamentos
    {
        public const string Criar = "departamentos.criar";
        public const string Listar = "departamentos.listar";
        public const string ListarFavoritos = "departamentos.listar-favoritos";
        public const string AdicionarFavorito = "departamentos.adicionar-favorito";
        public const string RemoverFavorito = "departamentos.remover-favorito";
        public const string Atualizar = "departamentos.atualizar";
        public const string Excluir = "departamentos.excluir";
        public const string ListarParaProcedimento = "departamentos.listar-para-procedimento";
    }

    public static class Gmuds
    {
        public const string Listar = "gmuds.listar";
        public const string Consultar = "gmuds.consultar";
        public const string ExportarPdf = "gmuds.exportar-pdf";
        public const string ListarParticipantes = "gmuds.listar-participantes";
        public const string ListarAmbientes = "gmuds.listar-ambientes";
        public const string Criar = "gmuds.criar";
        public const string Atualizar = "gmuds.atualizar";
        public const string Excluir = "gmuds.excluir";
        public const string Enviar = "gmuds.enviar";
        public const string AprovarEmergencial = "gmuds.aprovar-emergencial";
        public const string Cancelar = "gmuds.cancelar";
        public const string IniciarExecucao = "gmuds.iniciar-execucao";
        public const string RegistrarPasso = "gmuds.registrar-passo";
        public const string RegistrarComunicacao = "gmuds.registrar-comunicacao";
        public const string RegistrarValidacao = "gmuds.registrar-validacao";
        public const string EncerrarExecucao = "gmuds.encerrar-execucao";
        public const string RegistrarAvaliacao = "gmuds.registrar-avaliacao";
        public const string RegistrarOcorrencia = "gmuds.registrar-ocorrencia";
    }

    public static class MapasMentais
    {
        public const string Listar = "mapas-mentais.listar";
        public const string Consultar = "mapas-mentais.consultar";
        public const string ExportarPdf = "mapas-mentais.exportar-pdf";
        public const string ExportarSvg = "mapas-mentais.exportar-svg";
        public const string ConsultarEdicao = "mapas-mentais.consultar-edicao";
        public const string Criar = "mapas-mentais.criar";
        public const string IniciarRevisao = "mapas-mentais.iniciar-revisao";
        public const string AtualizarRevisao = "mapas-mentais.atualizar-revisao";
        public const string Publicar = "mapas-mentais.publicar";
        public const string DescartarRevisao = "mapas-mentais.descartar-revisao";
        public const string Excluir = "mapas-mentais.excluir";
        public const string Colaborar = "mapas-mentais.colaborar";
    }

    public static class Procedimentos
    {
        public const string Criar = "procedimentos.criar";
        public const string Listar = "procedimentos.listar";
        public const string Consultar = "procedimentos.consultar";
        public const string ExportarPdf = "procedimentos.exportar-pdf";
        public const string ConsultarEdicao = "procedimentos.consultar-edicao";
        public const string ListarRascunhos = "procedimentos.listar-rascunhos";
        public const string Atualizar = "procedimentos.atualizar";
        public const string Excluir = "procedimentos.excluir";
        public const string ExcluirRascunho = "procedimentos.excluir-rascunho";
    }

    public static class Comunicacao
    {
        public const string ConsultarAvisos = "comunicacao.consultar-avisos";
        public const string CriarAviso = "comunicacao.criar-aviso";
        public const string AtualizarAviso = "comunicacao.atualizar-aviso";
        public const string PublicarAviso = "comunicacao.publicar-aviso";
        public const string AgendarAviso = "comunicacao.agendar-aviso";
        public const string FixarAviso = "comunicacao.fixar-aviso";
        public const string ConfirmarCiencia = "comunicacao.confirmar-ciencia";
        public const string ConsultarIndicadoresCiencia = "comunicacao.consultar-indicadores-ciencia";
        public const string ConsultarVersoesAviso = "comunicacao.consultar-versoes-aviso";
        public const string ConsultarNotificacoes = "comunicacao.consultar-notificacoes";
        public const string MarcarNotificacoesLidas = "comunicacao.marcar-notificacoes-lidas";
        public const string ReceberNotificacoes = "comunicacao.receber-notificacoes";
    }

    public static IServiceCollection AddPermissionPolicies(this IServiceCollection services)
    {
        return services.AddAuthorization(options =>
        {
            Register(options, policy => policy.RequireAuthenticatedUser(),
                Arquivos.EnviarImagem, Arquivos.ConsultarImagem, Arquivos.Enviar, Arquivos.Listar, Arquivos.Baixar,
                Sessao.Consultar, Sessao.AlterarSenha, Sessao.Sair,
                Departamentos.Listar, Departamentos.ListarFavoritos, Departamentos.AdicionarFavorito,
                Departamentos.RemoverFavorito,
                Gmuds.Listar, Gmuds.Consultar, Gmuds.ExportarPdf, Gmuds.ListarAmbientes, Gmuds.AprovarEmergencial,
                Gmuds.IniciarExecucao, Gmuds.RegistrarPasso, Gmuds.RegistrarComunicacao, Gmuds.RegistrarValidacao,
                Gmuds.EncerrarExecucao, Gmuds.RegistrarAvaliacao, Gmuds.RegistrarOcorrencia,
                MapasMentais.Listar, MapasMentais.Consultar, MapasMentais.ExportarPdf, MapasMentais.ExportarSvg,
                Procedimentos.Listar, Procedimentos.Consultar, Procedimentos.ExportarPdf);

            Register(options, policy => policy.RequireAuthenticatedUser().RequireRole(Roles.Admin),
                Arquivos.Excluir,
                Administracao.CriarRole, Administracao.CriarUsuario, Administracao.ConsultarPoliticaSenha,
                Administracao.AtualizarUsuario, Administracao.AlterarStatusUsuario, Administracao.ListarUsuarios,
                Departamentos.Criar, Departamentos.Atualizar, Departamentos.Excluir);

            Register(options, policy => policy.RequireAuthenticatedUser().RequireRole(Roles.Admin, Roles.Editor),
                Departamentos.ListarParaProcedimento,
                Gmuds.ListarParticipantes, Gmuds.Criar, Gmuds.Atualizar, Gmuds.Excluir, Gmuds.Enviar, Gmuds.Cancelar,
                MapasMentais.ConsultarEdicao, MapasMentais.Criar, MapasMentais.IniciarRevisao,
                MapasMentais.AtualizarRevisao, MapasMentais.Publicar, MapasMentais.DescartarRevisao, MapasMentais.Excluir,
                MapasMentais.Colaborar,
                Procedimentos.Criar, Procedimentos.ConsultarEdicao, Procedimentos.ListarRascunhos, Procedimentos.Atualizar,
                Procedimentos.Excluir, Procedimentos.ExcluirRascunho);

            Register(options, policy => policy.RequireAssertion(_ => false),
                Administracao.GerenciarCategoriasAvisos, Administracao.GerenciarTiposGmud,
                Administracao.GerenciarAmbientesGmud, Administracao.GerenciarImpactosGmud, Administracao.ConsultarAuditoria,
                Comunicacao.ConsultarAvisos, Comunicacao.CriarAviso, Comunicacao.AtualizarAviso, Comunicacao.PublicarAviso,
                Comunicacao.AgendarAviso, Comunicacao.FixarAviso, Comunicacao.ConfirmarCiencia,
                Comunicacao.ConsultarIndicadoresCiencia, Comunicacao.ConsultarVersoesAviso,
                Comunicacao.ConsultarNotificacoes, Comunicacao.MarcarNotificacoesLidas, Comunicacao.ReceberNotificacoes);
        });
    }

    private static void Register(AuthorizationOptions options, Action<AuthorizationPolicyBuilder> configure,
        params string[] permissions)
    {
        foreach (var permission in permissions)
            options.AddPolicy(permission, configure);
    }
}
