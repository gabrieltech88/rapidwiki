using RapidWiki.Domain.Entities;
using RapidWiki.Domain.Enums;
using RapidWiki.Domain.Gmuds;
using static RapidWiki.Tests.Gmuds.GmudFixture;

namespace RapidWiki.Tests.Gmuds;

public class GmudFluxoTests
{
    [Fact]
    public void Nova_gmud_comeca_em_rascunho_sem_codigo_e_com_historico()
    {
        var gmud = Nova();

        Assert.Equal(StatusGmud.Rascunho, gmud.Status);
        Assert.Null(gmud.Codigo);
        Assert.Equal(AcaoGmud.Criada, Assert.Single(gmud.Historico).Acao);
    }

    [Fact]
    public void Titulo_acima_do_limite_e_recusado()
    {
        var dados = DadosValidos() with { Titulo = new string('a', Gmud.TituloTamanhoMaximo + 1) };

        Assert.Throws<GmudOperacaoInvalidaException>(() => Nova(dados));
    }

    [Fact]
    public void Novos_campos_sao_normalizados()
    {
        var gmud = Nova(DadosValidos() with
        {
            ProtocolosIxc = [" 123 ", "", "123", "456"],
            AmbientesAfetados = ["SISTEMA - WIKI", "INFRAESTRUTURA - POP", "SISTEMA - WIKI"],
            Prioridade = PrioridadeGmud.Critica
        });

        Assert.Equal(["123", "456"], gmud.ProtocolosIxc);
        Assert.Equal(["INFRAESTRUTURA - POP", "SISTEMA - WIKI"], gmud.AmbientesAfetados);
        Assert.Equal(PrioridadeGmud.Critica, gmud.Prioridade);
    }

    [Fact]
    public void Noc_atendimento_e_um_ambiente_aceito()
    {
        var gmud = Nova(DadosValidos() with { AmbientesAfetados = ["NOC - ATENDIMENTO"] });

        Assert.Equal(["NOC - ATENDIMENTO"], gmud.AmbientesAfetados);
    }

    [Fact]
    public void Documentacoes_sao_normalizadas()
    {
        var gmud = Nova(DadosValidos() with
        {
            Documentacoes = [" https://docs.exemplo.test/mudanca ", "", "http://wiki.exemplo.test/a", "https://docs.exemplo.test/mudanca"]
        });

        Assert.Equal(["https://docs.exemplo.test/mudanca", "http://wiki.exemplo.test/a"], gmud.Documentacoes);
    }

    [Theory]
    [InlineData("javascript:alert(1)")]
    [InlineData("ftp://arquivos.exemplo.test/plano.pdf")]
    [InlineData("docs.exemplo.test/sem-esquema")]
    public void Documentacao_que_nao_e_http_ou_https_e_recusada(string documentacao) =>
        Assert.Throws<GmudOperacaoInvalidaException>(() =>
            Nova(DadosValidos() with { Documentacoes = [documentacao] }));

    [Fact]
    public void Comunicacao_guarda_o_usuario_avisado()
    {
        var usuarioId = Guid.NewGuid();
        var gmud = Nova(DadosValidos() with
        {
            Comunicacoes = [new DadosComunicacao("Fulano", "fulano@exemplo.test", CanalComunicacao.Email, MomentoComunicacao.Antes, usuarioId)]
        });

        Assert.Equal(usuarioId, Assert.Single(gmud.Comunicacoes).UsuarioId);
    }

    [Fact]
    public void Ambiente_fora_da_lista_e_recusado() =>
        Assert.Throws<GmudOperacaoInvalidaException>(() =>
            Nova(DadosValidos() with { AmbientesAfetados = ["SISTEMA - INEXISTENTE"] }));

    [Fact]
    public void Fluxo_normal_completo_ate_concluida()
    {
        var gmud = Concluida();

        Assert.Equal(StatusGmud.Concluida, gmud.Status);
        Assert.Equal(Codigo, gmud.Codigo);
        Assert.NotNull(gmud.ConcluidaEm);
        Assert.Null(gmud.AprovadorId);
        Assert.Equal(
            [
                AcaoGmud.Criada, AcaoGmud.Enviada, AcaoGmud.ValidacaoRegistrada, AcaoGmud.Aprovada,
                AcaoGmud.ExecucaoIniciada, AcaoGmud.ExecucaoEncerrada, AcaoGmud.AvaliacaoRegistrada, AcaoGmud.Concluida
            ],
            gmud.Historico.Select(h => h.Acao));
    }

    [Fact]
    public void Historico_registra_o_papel_de_cada_acao()
    {
        var gmud = Concluida();

        Assert.Equal(
            [
                PapelGmud.Solicitante, PapelGmud.Solicitante, PapelGmud.Validador, PapelGmud.Validador,
                PapelGmud.ResponsavelTecnico, PapelGmud.ResponsavelTecnico, PapelGmud.Validador, PapelGmud.Validador
            ],
            gmud.Historico.Select(h => h.Papel));
    }

    [Fact]
    public void Envio_com_erros_e_recusado_e_mantem_rascunho()
    {
        var gmud = Nova(DadosValidos() with { PassosExecucao = [] });

        var erro = RegraFalha(() => gmud.Enviar(Solicitante, Codigo));

        Assert.Equal(SituacaoRegra.Erro, Regra(erro.Regras, "E06").Situacao);
        Assert.Equal(StatusGmud.Rascunho, gmud.Status);
        Assert.Null(gmud.Codigo);
    }

    [Fact]
    public void Somente_o_solicitante_envia() =>
        Assert.Throws<UnauthorizedAccessException>(() => Nova().Enviar(ValidadorA, Codigo));

    [Fact]
    public void Envio_leva_para_validacao() =>
        Assert.Equal(StatusGmud.EmValidacao, Enviada().Status);

    [Fact]
    public void Aprovada_somente_quando_todos_os_validadores_estao_de_acordo()
    {
        var gmud = Enviada(DadosDoisValidadores());

        gmud.RegistrarValidacao(AtorValidadorA, StatusValidacao.DeAcordo, null);
        Assert.Equal(StatusGmud.EmValidacao, gmud.Status);
        Assert.Equal(StatusValidacao.DeAcordo, gmud.Validadores.Single(v => v.UsuarioId == ValidadorA).StatusValidacao);

        gmud.RegistrarValidacao(AtorValidadorB, StatusValidacao.DeAcordo, "Sem objeção.");
        Assert.Equal(StatusGmud.Aprovada, gmud.Status);
        Assert.Equal(AcaoGmud.Aprovada, gmud.Historico.Last().Acao);
    }

    [Fact]
    public void Editor_nao_apontado_como_validador_nao_valida() =>
        Assert.Throws<UnauthorizedAccessException>(() =>
            Enviada().RegistrarValidacao(AtorValidadorB, StatusValidacao.DeAcordo, null));

    [Fact]
    public void Validador_que_perdeu_o_perfil_editor_nao_valida()
    {
        var gmud = Enviada();
        var semPerfil = Ator(ValidadorA, gestor: false, gerente: false);

        Assert.Throws<UnauthorizedAccessException>(() =>
            gmud.RegistrarValidacao(semPerfil, StatusValidacao.DeAcordo, null));
    }

    [Fact]
    public void Solicitante_responsavel_tecnico_e_executor_nao_validam()
    {
        var gmud = Enviada();

        Assert.Throws<UnauthorizedAccessException>(() =>
            gmud.RegistrarValidacao(AtorSolicitante, StatusValidacao.DeAcordo, null));
        Assert.Throws<UnauthorizedAccessException>(() =>
            gmud.RegistrarValidacao(Ator(ResponsavelTecnico, gestor: true, gerente: false), StatusValidacao.DeAcordo, null));
        Assert.Throws<UnauthorizedAccessException>(() =>
            gmud.RegistrarValidacao(Ator(Executor, gestor: true, gerente: false), StatusValidacao.DeAcordo, null));
    }

    [Fact]
    public void Gestor_envolvido_e_responsavel_de_passo_nao_recebem_autorizacao_operacional()
    {
        var dados = DadosValidos() with
        {
            GestorIds = [Gerente],
            PassosExecucao =
            [
                new DadosPasso("Executar a alteração", "Gestor de operações", Gerente),
                new DadosPasso("Validar o resultado", "Gerente de operações")
            ]
        };
        var gmud = Nova(dados);
        var participante = Ator(Gerente, gestor: true, gerente: false);

        Assert.Equal(Gerente, Assert.Single(gmud.GestoresEnvolvidos).UsuarioId);
        Assert.Equal(Gerente, gmud.PassosExecucao.First().ResponsavelUsuarioId);
        Assert.Equal("Gerente de operações", gmud.PassosExecucao.Last().Responsavel);
        Assert.Null(gmud.PassosExecucao.Last().ResponsavelUsuarioId);
        Assert.False(gmud.PodeValidar(participante));
        Assert.False(gmud.PodeOperarExecucao(participante));
        Assert.False(gmud.PodeAprovarEmergencial(participante));

        Assert.Throws<UnauthorizedAccessException>(() => gmud.RegistrarValidacao(participante, StatusValidacao.DeAcordo, null));
        Assert.Throws<UnauthorizedAccessException>(() => gmud.IniciarExecucao(participante, Codigo));

        var emergencial = EmergencialEmExecucao(dados with { Tipo = TipoGmud.Emergencial });
        Assert.Throws<UnauthorizedAccessException>(() => emergencial.AprovarEmergencial(participante, null));
    }

    [Fact]
    public void Atribuicoes_de_gestores_e_responsaveis_de_passos_ficam_auditadas_ao_editar()
    {
        var inicial = DadosValidos() with
        {
            GestorIds = [Gerente],
            PassosExecucao = [new DadosPasso("Executar a alteração", "Equipe A", Gerente)]
        };
        var gmud = Nova(inicial);
        var atualizado = inicial with
        {
            GestorIds = [],
            PassosExecucao = [new DadosPasso("Executar a alteração", "Equipe B")]
        };

        gmud.Atualizar(Solicitante, atualizado);

        var historico = gmud.Historico.Last(item => item.Acao == AcaoGmud.AtribuicoesAlteradas);
        Assert.Contains($"Gestores envolvidos removidos: {Gerente}", historico.Comentario);
        Assert.Contains("Equipe A", historico.Comentario);
        Assert.Contains("Equipe B", historico.Comentario);
        Assert.Empty(gmud.GestoresEnvolvidos);
        Assert.Null(Assert.Single(gmud.PassosExecucao).ResponsavelUsuarioId);
    }

    [Fact]
    public void Nao_de_acordo_exige_motivo_e_devolve_para_rascunho_zerando_as_validacoes()
    {
        var gmud = Enviada(DadosDoisValidadores());
        gmud.RegistrarValidacao(AtorValidadorA, StatusValidacao.DeAcordo, null);

        Assert.Throws<GmudOperacaoInvalidaException>(() =>
            gmud.RegistrarValidacao(AtorValidadorB, StatusValidacao.NaoDeAcordo, ""));

        gmud.RegistrarValidacao(AtorValidadorB, StatusValidacao.NaoDeAcordo, "Janela coincide com o plantão.");

        Assert.Equal(StatusGmud.Rascunho, gmud.Status);
        Assert.Equal(Codigo, gmud.Codigo);
        Assert.All(gmud.Validadores, v => Assert.Equal(StatusValidacao.Pendente, v.StatusValidacao));
        var historico = gmud.Historico.TakeLast(2).ToList();
        Assert.Equal(AcaoGmud.ValidacaoRegistrada, historico[0].Acao);
        Assert.Contains("plantão", historico[0].Comentario);
        Assert.Equal(AcaoGmud.Devolvida, historico[1].Acao);
        Assert.Equal(PapelGmud.Validador, historico[1].Papel);

        gmud.Enviar(Solicitante, "GMUD-2026-0099");
        Assert.Equal(Codigo, gmud.Codigo);
    }

    [Fact]
    public void Validacao_so_e_aceita_em_validacao()
    {
        var rascunho = Nova();
        Assert.Throws<GmudOperacaoInvalidaException>(() =>
            rascunho.RegistrarValidacao(AtorValidadorA, StatusValidacao.DeAcordo, null));

        var aprovada = Aprovada();
        Assert.Throws<GmudOperacaoInvalidaException>(() =>
            aprovada.RegistrarValidacao(AtorValidadorA, StatusValidacao.DeAcordo, null));
    }

    [Fact]
    public void Editar_gmud_aprovada_volta_para_validacao_e_zera_as_validacoes()
    {
        var gmud = Aprovada();

        gmud.Atualizar(Solicitante, DadosValidos() with { Titulo = "Troca do roteador do site Centro (nova data)" });

        Assert.Equal(StatusGmud.EmValidacao, gmud.Status);
        Assert.All(gmud.Validadores, v => Assert.Equal(StatusValidacao.Pendente, v.StatusValidacao));
        Assert.Equal(AcaoGmud.AlteradaAposAprovacao, gmud.Historico.Last().Acao);
    }

    [Fact]
    public void Editar_gmud_aprovada_com_dados_invalidos_e_recusado() =>
        RegraFalha(() => Aprovada().Atualizar(Solicitante, DadosValidos() with { ValidadorIds = [] }));

    [Fact]
    public void Gmud_em_validacao_nao_pode_ser_editada() =>
        Assert.Throws<GmudOperacaoInvalidaException>(() => Enviada().Atualizar(Solicitante, DadosValidos()));

    [Fact]
    public void Somente_o_solicitante_edita() =>
        Assert.Throws<UnauthorizedAccessException>(() => Nova().Atualizar(ValidadorA, DadosValidos()));

    [Fact]
    public void Cancelar_exige_motivo()
    {
        var gmud = Aprovada();

        Assert.Throws<GmudOperacaoInvalidaException>(() => gmud.Cancelar(Solicitante, " "));

        gmud.Cancelar(Solicitante, "Fornecedor adiou a entrega do equipamento.");

        Assert.Equal(StatusGmud.Cancelada, gmud.Status);
    }

    [Fact]
    public void Quem_nao_e_responsavel_tecnico_nem_executor_nao_inicia_a_execucao()
    {
        var gmud = Aprovada();

        Assert.Throws<UnauthorizedAccessException>(() => gmud.IniciarExecucao(AtorValidadorA, Codigo));
        Assert.Throws<UnauthorizedAccessException>(() => gmud.IniciarExecucao(AtorComum, Codigo));
    }

    [Fact]
    public void Executor_pode_iniciar_registrar_passos_e_encerrar()
    {
        var gmud = Aprovada();

        gmud.IniciarExecucao(AtorExecutor, Codigo);
        Assert.Equal(PapelGmud.Executor, gmud.Historico.Last().Papel);

        foreach (var passo in gmud.PassosExecucao)
        {
            gmud.RegistrarStatusPasso(AtorExecutor, passo.Id, StatusPassoGmud.Feito);
        }

        gmud.EncerrarExecucao(AtorExecutor, DateTime.UtcNow.AddMinutes(1), ResultadoGmud.Sucesso, null);

        Assert.All(gmud.PassosExecucao, p => Assert.Equal(Executor, p.ExecutadoPorId));
        var encerramento = gmud.Historico.Last();
        Assert.Equal(AcaoGmud.ExecucaoEncerrada, encerramento.Acao);
        Assert.Equal(Executor, encerramento.UsuarioId);
        Assert.Equal(PapelGmud.Executor, encerramento.Papel);
        Assert.Equal(StatusGmud.ValidacaoExecucao, gmud.Status);
    }

    [Fact]
    public void Solicitante_que_nao_executa_nao_registra_passos()
    {
        var gmud = EmExecucao();

        Assert.Throws<UnauthorizedAccessException>(() =>
            gmud.RegistrarStatusPasso(AtorSolicitante, gmud.PassosExecucao.First().Id, StatusPassoGmud.Feito));
    }

    [Fact]
    public void Gmud_normal_nao_inicia_sem_validacao() =>
        Assert.Throws<GmudOperacaoInvalidaException>(() => Enviada().IniciarExecucao(AtorTecnico, Codigo));

    [Fact]
    public void Encerrar_execucao_leva_para_validacao_da_execucao_e_nao_conclui()
    {
        var gmud = EmValidacaoExecucao();

        Assert.Equal(StatusGmud.ValidacaoExecucao, gmud.Status);
        Assert.Null(gmud.ConcluidaEm);
        Assert.False(gmud.AceitaOcorrencias(DateTime.UtcNow));
    }

    [Fact]
    public void Conclui_quando_o_ultimo_validador_comenta_a_execucao()
    {
        var gmud = EmValidacaoExecucao(DadosDoisValidadores());

        gmud.RegistrarAvaliacao(AtorValidadorA, StatusAvaliacao.ComRessalvas, "Atendimento ficou lento por 10 minutos.");
        Assert.Equal(StatusGmud.ValidacaoExecucao, gmud.Status);
        Assert.Equal(StatusAvaliacao.ComRessalvas, gmud.Validadores.Single(v => v.UsuarioId == ValidadorA).StatusAvaliacao);

        gmud.RegistrarAvaliacao(AtorValidadorB, StatusAvaliacao.SemRessalvas, "Sem impacto percebido.");
        Assert.Equal(StatusGmud.Concluida, gmud.Status);
        Assert.NotNull(gmud.ConcluidaEm);
        Assert.Equal(AcaoGmud.Concluida, gmud.Historico.Last().Acao);
    }

    [Fact]
    public void Avaliacao_exige_comentario_validador_apontado_e_status_correto()
    {
        var gmud = EmValidacaoExecucao();

        Assert.Throws<GmudOperacaoInvalidaException>(() =>
            gmud.RegistrarAvaliacao(AtorValidadorA, StatusAvaliacao.SemRessalvas, " "));
        Assert.Throws<UnauthorizedAccessException>(() =>
            gmud.RegistrarAvaliacao(AtorValidadorB, StatusAvaliacao.SemRessalvas, "Ok"));
        Assert.Throws<UnauthorizedAccessException>(() =>
            gmud.RegistrarAvaliacao(AtorTecnico, StatusAvaliacao.SemRessalvas, "Ok"));

        var emExecucao = EmExecucao();
        Assert.Throws<GmudOperacaoInvalidaException>(() =>
            emExecucao.RegistrarAvaliacao(AtorValidadorA, StatusAvaliacao.SemRessalvas, "Ok"));
    }

    [Fact]
    public void Ocorrencia_registrada_por_qualquer_usuario_dentro_do_prazo()
    {
        var gmud = Concluida();
        var leitor = Guid.NewGuid();

        var ocorrencia = gmud.RegistrarOcorrencia(leitor, TipoOcorrencia.Problema, "Relatório com erro após a troca.", DepartamentoAfetado, DateTime.UtcNow);

        Assert.Equal(leitor, ocorrencia.RegistradaPorId);
        Assert.Single(gmud.Ocorrencias);
        Assert.Equal(gmud.ConcluidaEm!.Value.AddDays(Gmud.PrazoOcorrenciasDias), gmud.OcorrenciasAte);
    }

    [Fact]
    public void Ocorrencia_recusada_depois_de_10_dias()
    {
        var gmud = Concluida();
        var depoisDoPrazo = gmud.ConcluidaEm!.Value.AddDays(Gmud.PrazoOcorrenciasDias).AddMinutes(1);

        Assert.Throws<GmudOperacaoInvalidaException>(() =>
            gmud.RegistrarOcorrencia(Solicitante, TipoOcorrencia.ImpactoAcimaDoPrevisto, "Atendimento parado.", null, depoisDoPrazo));
        Assert.False(gmud.AceitaOcorrencias(depoisDoPrazo));
    }

    [Fact]
    public void Ocorrencia_exige_gmud_concluida_e_descricao()
    {
        Assert.Throws<GmudOperacaoInvalidaException>(() =>
            EmValidacaoExecucao().RegistrarOcorrencia(Solicitante, TipoOcorrencia.Outro, "Algo", null, DateTime.UtcNow));
        Assert.Throws<GmudOperacaoInvalidaException>(() =>
            Concluida().RegistrarOcorrencia(Solicitante, TipoOcorrencia.Outro, " ", null, DateTime.UtcNow));
    }

    [Fact]
    public void Gmud_de_correcao_nasce_ligada_a_uma_concluida()
    {
        var origem = Concluida();

        var correcao = new Gmud(Solicitante, DadosValidos() with { Titulo = "Correção da troca do roteador" }, origem);

        Assert.Equal(origem.Id, correcao.GmudOrigemId);
        Assert.Contains(Codigo, correcao.Historico.Single().Comentario);
        Assert.Throws<GmudOperacaoInvalidaException>(() => new Gmud(Solicitante, DadosValidos(), Aprovada()));
    }

    [Fact]
    public void Emergencial_vai_direto_para_execucao_com_aprovacao_pendente()
    {
        var gmud = Nova(DadosEmergencial());

        Assert.Throws<GmudOperacaoInvalidaException>(() => gmud.Enviar(Solicitante, Codigo));

        gmud.IniciarExecucao(AtorTecnico, Codigo);

        Assert.Equal(StatusGmud.EmExecucao, gmud.Status);
        Assert.Equal(Codigo, gmud.Codigo);
        Assert.True(gmud.AprovacaoPendente);
    }

    [Fact]
    public void Somente_gerente_aprova_a_emergencial()
    {
        var gmud = EmergencialEmExecucao();

        Assert.Throws<UnauthorizedAccessException>(() => gmud.AprovarEmergencial(AtorValidadorA, null));

        var solicitanteGerente = Ator(Solicitante, gestor: true, gerente: true);
        var erro = RegraFalha(() => gmud.AprovarEmergencial(solicitanteGerente, null));
        Assert.Equal(SituacaoRegra.Erro, Regra(erro.Regras, "A01").Situacao);

        gmud.AprovarEmergencial(AtorGerente, "Ciente da emergência.");

        Assert.False(gmud.AprovacaoPendente);
        Assert.Equal(Gerente, gmud.AprovadorId);
        Assert.Equal(PapelGmud.Gerente, gmud.Historico.Last().Papel);
        Assert.Equal(StatusGmud.EmExecucao, gmud.Status);
        Assert.Throws<GmudOperacaoInvalidaException>(() => gmud.AprovarEmergencial(AtorGerente, null));
    }

    [Fact]
    public void Gmud_normal_nao_tem_aprovacao_de_gerente() =>
        Assert.Throws<GmudOperacaoInvalidaException>(() => EmExecucao().AprovarEmergencial(AtorGerente, null));

    [Fact]
    public void Emergencial_so_conclui_com_avaliacoes_e_aprovacao_do_gerente()
    {
        var gmud = Preparar(EmergencialEmExecucao());
        Encerrar(gmud);
        TodosAvaliam(gmud);

        Assert.Equal(StatusGmud.ValidacaoExecucao, gmud.Status);
        Assert.Equal(SituacaoRegra.Erro, GmudRegras.C02AprovacaoEmergencial(gmud).Situacao);

        gmud.AprovarEmergencial(AtorGerente, null);

        Assert.Equal(StatusGmud.Concluida, gmud.Status);
        Assert.Equal(PapelGmud.Gerente, gmud.Historico.Last().Papel);
    }

    [Fact]
    public void Emergencial_aprovada_durante_a_execucao_conclui_com_o_ultimo_comentario()
    {
        var gmud = Preparar(EmergencialEmExecucao());
        gmud.AprovarEmergencial(AtorGerente, null);
        Encerrar(gmud);

        TodosAvaliam(gmud);

        Assert.Equal(StatusGmud.Concluida, gmud.Status);
    }

    [Fact]
    public void Emergencial_tambem_passa_pelas_regras_de_envio()
    {
        var gmud = Nova(DadosEmergencial() with { ValidadorIds = [] });

        RegraFalha(() => gmud.IniciarExecucao(AtorTecnico, Codigo));

        Assert.Equal(StatusGmud.Rascunho, gmud.Status);
    }

    [Fact]
    public void Rascunho_sem_codigo_pode_ser_excluido_somente_pelo_solicitante()
    {
        var gmud = Nova();

        Assert.True(gmud.PodeSerExcluidaPor(Solicitante));
        Assert.False(gmud.PodeSerExcluidaPor(ValidadorA));
    }

    [Fact]
    public void Rascunho_devolvido_com_codigo_nao_pode_ser_excluido()
    {
        var gmud = Enviada();
        gmud.RegistrarValidacao(AtorValidadorA, StatusValidacao.NaoDeAcordo, "Ajustar a janela.");

        Assert.Equal(StatusGmud.Rascunho, gmud.Status);
        Assert.False(gmud.PodeSerExcluidaPor(Solicitante));
    }

    [Fact]
    public void Datas_sem_fuso_sao_tratadas_como_utc()
    {
        var local = new DateTime(2026, 12, 20, 2, 0, 0, DateTimeKind.Unspecified);

        var gmud = Nova(DadosValidos() with { InicioPrevisto = local });

        Assert.Equal(DateTimeKind.Utc, gmud.InicioPrevisto!.Value.Kind);
    }
}
