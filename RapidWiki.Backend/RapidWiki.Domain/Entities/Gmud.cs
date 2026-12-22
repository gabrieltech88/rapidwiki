using RapidWiki.Domain.Enums;
using RapidWiki.Domain.Gmuds;

namespace RapidWiki.Domain.Entities;

/// <summary>
/// Requisição de mudança (GMUD). Os métodos públicos desta classe são o único ponto de mudança de status:
/// cada transição confere o status atual, quem está agindo e as regras de <see cref="GmudRegras"/>.
/// </summary>
public class Gmud
{
    public const int TituloTamanhoMaximo = 120;
    public const int TextoCurtoTamanhoMaximo = 200;
    public const int ProtocoloTamanhoMaximo = 50;
    public const int DocumentacaoTamanhoMaximo = 2048;

    /// <summary>
    /// A duração da indisponibilidade é estimada em blocos de 30 minutos.
    /// </summary>
    public const int BlocoIndisponibilidadeMinutos = 30;

    /// <summary>
    /// Dias corridos após a conclusão em que ainda é possível registrar ocorrências.
    /// Depois disso a GMUD está encerrada definitivamente.
    /// </summary>
    public const int PrazoOcorrenciasDias = 10;

    public Guid Id { get; private set; }
    public long Versao { get; private set; }
    public string? Codigo { get; private set; }
    public string Titulo { get; private set; } = string.Empty;
    public TipoGmud Tipo { get; private set; }
    public PrioridadeGmud Prioridade { get; private set; }
    public StatusGmud Status { get; private set; }

    public Guid SolicitanteId { get; private set; }
    public Usuario Solicitante { get; private set; } = null!;

    public string OQueSeraFeito { get; private set; } = string.Empty;
    public string Justificativa { get; private set; } = string.Empty;

    /// <summary>
    /// Protocolos do IXC (ERP) relacionados à mudança.
    /// </summary>
    public List<string> ProtocolosIxc { get; private set; } = [];

    /// <summary>
    /// Nomes dos ambientes registrados na GMUD.
    /// </summary>
    public List<string> AmbientesAfetados { get; private set; } = [];
    public ICollection<GmudEnvironmentSelection> AmbientesSelecionados { get; private set; } = [];
    public Guid? ImpactoOpcaoId { get; private set; }
    public string? ImpactoOpcaoNome { get; private set; }

    public void RegistrarCatalogos(IReadOnlyList<(Guid Id, string Nome)> ambientes, Guid? impactoId, string? impactoNome)
    {
        var ids = ambientes.Select(item => item.Id).ToHashSet();
        foreach (var removido in AmbientesSelecionados.Where(item => !ids.Contains(item.AmbienteId)).ToArray())
            AmbientesSelecionados.Remove(removido);

        var mantidos = AmbientesSelecionados.Select(item => item.AmbienteId).ToHashSet();
        foreach (var item in ambientes.Where(item => !mantidos.Contains(item.Id)))
            AmbientesSelecionados.Add(new GmudEnvironmentSelection(item.Id, item.Nome));

        AmbientesAfetados = NormalizarAmbientes(ambientes.Select(item => item.Nome));
        ImpactoOpcaoId = impactoId;
        ImpactoOpcaoNome = impactoNome;
    }

    /// <summary>
    /// Endereços (http ou https) da documentação da mudança.
    /// </summary>
    public List<string> Documentacoes { get; private set; } = [];

    public bool HaveraIndisponibilidade { get; private set; }
    public int? DuracaoIndisponibilidadeMinutos { get; private set; }

    /// <summary>
    /// A mudança pode impactar clientes. Exige a quantidade estimada; a observação é opcional.
    /// </summary>
    public bool ImpactaClientes { get; private set; }
    public int? QuantidadeClientes { get; private set; }
    public string ObservacaoClientes { get; private set; } = string.Empty;

    public NivelRisco Risco { get; private set; }

    /// <summary>
    /// Risco que se corre durante a mudança.
    /// </summary>
    public string RiscoExecucao { get; private set; } = string.Empty;
    public string RiscoNaoImplementacao { get; private set; } = string.Empty;

    public DateTime? InicioPrevisto { get; private set; }
    public DateTime? FimPrevisto { get; private set; }
    public DateTime? Deadline { get; private set; }

    /// <summary>
    /// Data alternativa (backup), já agendada e comunicada, para o caso de a mudança não ocorrer no início previsto.
    /// </summary>
    public DateTime? DataAlternativa { get; private set; }

    /// <summary>
    /// Backup de dados feito antes da mudança.
    /// </summary>
    public bool PrecisaBackup { get; private set; }
    public string BackupResponsavel { get; private set; } = string.Empty;
    public DateTime? BackupEm { get; private set; }

    public Guid? ResponsavelTecnicoId { get; private set; }
    public Usuario? ResponsavelTecnico { get; private set; }

    /// <summary>
    /// Material necessário para implementar a mudança.
    /// </summary>
    public string RecursosNecessarios { get; private set; } = string.Empty;

    /// <summary>
    /// Gerente que aprovou a GMUD emergencial. A GMUD normal é aprovada pelos validadores e não tem aprovador.
    /// </summary>
    public Guid? AprovadorId { get; private set; }
    public Usuario? Aprovador { get; private set; }
    public DateTime? AprovadoEm { get; private set; }
    public string? ParecerAprovacao { get; private set; }

    public DateTime? InicioReal { get; private set; }
    public DateTime? FimReal { get; private set; }
    public ResultadoGmud? Resultado { get; private set; }
    public string ObservacoesEncerramento { get; private set; } = string.Empty;
    public DateTime? ConcluidaEm { get; private set; }

    /// <summary>
    /// GMUD concluída que esta GMUD corrige.
    /// </summary>
    public Guid? GmudOrigemId { get; private set; }
    public Gmud? GmudOrigem { get; private set; }

    public DateTime CriadoEm { get; private set; }
    public DateTime AtualizadoEm { get; private set; }

    public GmudTipoCatalogo? TipoCatalogo { get; private set; }
    public ICollection<Departamento> DepartamentosImpactados { get; private set; } = [];
    public ICollection<GmudExecutor> Executores { get; private set; } = [];
    public ICollection<GmudValidador> Validadores { get; private set; } = [];
    public ICollection<GmudGestorEnvolvido> GestoresEnvolvidos { get; private set; } = [];
    public ICollection<GmudPasso> Passos { get; private set; } = [];
    public ICollection<GmudComunicacao> Comunicacoes { get; private set; } = [];
    public ICollection<GmudHistorico> Historico { get; private set; } = [];
    public ICollection<GmudOcorrencia> Ocorrencias { get; private set; } = [];
    public ICollection<Gmud> Correcoes { get; private set; } = [];

    public IEnumerable<GmudPasso> PassosExecucao => Passos.OrderBy(p => p.Ordem);

    /// <summary>
    /// GMUD emergencial executada que ainda aguarda a aprovação posterior de um gerente.
    /// </summary>
    public bool AprovacaoPendente =>
        Tipo == TipoGmud.Emergencial
        && AprovadorId is null
        && Status is StatusGmud.EmExecucao or StatusGmud.ValidacaoExecucao;

    public DateTime? OcorrenciasAte => ConcluidaEm?.AddDays(PrazoOcorrenciasDias);

    public bool AceitaOcorrencias(DateTime agora) =>
        Status == StatusGmud.Concluida && agora <= OcorrenciasAte;

    private Gmud()
    {
    }

    /// <param name="gmudOrigem">GMUD concluída que esta corrige, quando for uma GMUD de correção.</param>
    public Gmud(Guid solicitanteId, DadosGmud dados, Gmud? gmudOrigem = null,
        IReadOnlyList<Departamento>? departamentosImpactados = null)
    {
        if (gmudOrigem is not null && gmudOrigem.Status != StatusGmud.Concluida)
        {
            throw new GmudOperacaoInvalidaException("Só é possível criar uma GMUD de correção a partir de uma GMUD concluída.");
        }

        Id = Guid.NewGuid();
        SolicitanteId = solicitanteId;
        Status = StatusGmud.Rascunho;
        CriadoEm = DateTime.UtcNow;
        GmudOrigemId = gmudOrigem?.Id;

        AplicarDados(dados);
        var comentario = gmudOrigem is null ? null : $"GMUD de correção de {gmudOrigem.Codigo}.";
        RegistrarHistorico(solicitanteId, PapelGmud.Solicitante, AcaoGmud.Criada, null,
            comentario);
        RegistrarDepartamentosImpactados(solicitanteId, departamentosImpactados, null);
    }

    public bool PodeSerEditadaPor(Guid usuarioId) =>
        usuarioId == SolicitanteId && Status is StatusGmud.Rascunho or StatusGmud.Aprovada;

    public bool PodeSerExcluidaPor(Guid usuarioId) =>
        usuarioId == SolicitanteId && Status == StatusGmud.Rascunho && Codigo is null;

    /// <summary>
    /// Responsável técnico ou executor: operam a execução no sistema (iniciar, registrar passos e encerrar).
    /// O histórico guarda o papel de quem agiu.
    /// </summary>
    public bool PodeOperarExecucao(AtorGmud ator) =>
        ator.Id == ResponsavelTecnicoId || Executores.Any(e => e.UsuarioId == ator.Id);

    /// <summary>
    /// Validador apontado na GMUD, com perfil Editor ou Admin, que não seja o solicitante, o responsável técnico
    /// nem um executor. A regra E02 impede apontar esses usuários; a conferência aqui cobre mudanças de perfil.
    /// </summary>
    public bool PodeValidar(AtorGmud ator) =>
        ator.PerfilGestor
        && Validadores.Any(v => v.UsuarioId == ator.Id)
        && ator.Id != SolicitanteId
        && !PodeOperarExecucao(ator);

    public bool PodeAprovarEmergencial(AtorGmud ator) =>
        ator.Gerente && AprovacaoPendente && ator.Id != SolicitanteId;

    /// <summary>
    /// Atualiza os dados. Em uma GMUD aprovada, a alteração exige as regras de envio e devolve a GMUD
    /// para a validação.
    /// </summary>
    public void Atualizar(Guid usuarioId, DadosGmud dados,
        IReadOnlyList<Departamento>? departamentosImpactados = null)
    {
        ExigirUsuario(usuarioId == SolicitanteId, "Somente o solicitante pode editar a GMUD.");
        ExigirStatus("editar", StatusGmud.Rascunho, StatusGmud.Aprovada);

        if (Status == StatusGmud.Rascunho)
        {
            var atribuicoes = ResumoAlteracoesAtribuicoes(dados,
                GestoresEnvolvidos.Select(gestor => gestor.UsuarioId),
                PassosExecucao.Select(passo => (passo.Responsavel, passo.ResponsavelUsuarioId)));
            AplicarDados(dados);
            RegistrarHistorico(usuarioId, PapelGmud.Solicitante, AcaoGmud.Editada, Status, null);
            RegistrarHistoricoAtribuicoes(usuarioId, atribuicoes, Status);
            RegistrarDepartamentosImpactados(usuarioId, departamentosImpactados, Status);
            return;
        }

        if (dados.Tipo != Tipo)
        {
            throw new GmudOperacaoInvalidaException("O tipo de uma GMUD aprovada não pode ser alterado.");
        }

        var comentarioAtribuicoes = ResumoAlteracoesAtribuicoes(dados,
            GestoresEnvolvidos.Select(gestor => gestor.UsuarioId),
            PassosExecucao.Select(passo => (passo.Responsavel, passo.ResponsavelUsuarioId)));
        AplicarDados(dados);
        ExigirRegras(GmudRegras.Envio(this));

        LimparValidacoes();
        var statusAnterior = Status;
        MudarStatus(usuarioId, PapelGmud.Solicitante, StatusGmud.EmValidacao, AcaoGmud.AlteradaAposAprovacao,
            "Alterada após a aprovação; os validadores precisam validar de novo.");
        RegistrarHistoricoAtribuicoes(usuarioId, comentarioAtribuicoes, statusAnterior);
        RegistrarDepartamentosImpactados(usuarioId, departamentosImpactados, statusAnterior);
    }

    private void RegistrarDepartamentosImpactados(Guid ator, IReadOnlyList<Departamento>? departamentos, StatusGmud? anterior)
    {
        if (departamentos is null)
            return;

        var removidos = DepartamentosImpactados.ExceptBy(departamentos.Select(item => item.Id), item => item.Id)
            .OrderBy(item => item.Nome).ToArray();
        var adicionados = departamentos.ExceptBy(DepartamentosImpactados.Select(item => item.Id), item => item.Id)
            .OrderBy(item => item.Nome).ToArray();
        if (removidos.Length == 0 && adicionados.Length == 0)
            return;

        foreach (var item in removidos)
            DepartamentosImpactados.Remove(item);
        foreach (var item in adicionados)
            DepartamentosImpactados.Add(item);

        var alteracoes = new List<string>();
        if (adicionados.Length > 0)
            alteracoes.Add($"Adicionados: {string.Join(", ", adicionados.Select(item => item.Nome))}");
        if (removidos.Length > 0)
            alteracoes.Add($"Removidos: {string.Join(", ", removidos.Select(item => item.Nome))}");
        RegistrarHistorico(ator, PapelGmud.Solicitante, AcaoGmud.DepartamentosImpactadosAlterados, anterior,
            string.Join("\n", alteracoes));
    }

    /// <summary>
    /// Envia uma GMUD normal para a validação. O código só é atribuído no primeiro envio.
    /// </summary>
    public void Enviar(Guid usuarioId, string proximoCodigo)
    {
        ExigirUsuario(usuarioId == SolicitanteId, "Somente o solicitante pode enviar a GMUD.");
        ExigirStatus("enviar para validação", StatusGmud.Rascunho);

        if (Tipo != TipoGmud.Normal)
        {
            throw new GmudOperacaoInvalidaException(
                "A GMUD emergencial não passa por validação prévia: o responsável técnico inicia a execução.");
        }

        ExigirRegras(GmudRegras.Envio(this));
        AtribuirCodigo(proximoCodigo);
        MudarStatus(usuarioId, PapelGmud.Solicitante, StatusGmud.EmValidacao, AcaoGmud.Enviada, null);
    }

    /// <summary>
    /// O validador registra se está De acordo com o plano. Quando todos estão De acordo, a GMUD fica aprovada.
    /// Não de acordo devolve a GMUD ao solicitante e zera as validações, porque o plano vai mudar.
    /// </summary>
    public void RegistrarValidacao(AtorGmud ator, StatusValidacao status, string? observacao)
    {
        var validador = ValidadorDo(ator, "a validação");

        if (Status != StatusGmud.EmValidacao)
        {
            throw new GmudOperacaoInvalidaException(
                $"A validação é registrada enquanto a GMUD está em validação. Status atual: {GmudTextos.Status(Status)}.");
        }

        if (status is not (StatusValidacao.DeAcordo or StatusValidacao.NaoDeAcordo))
        {
            throw new GmudOperacaoInvalidaException("Escolha De acordo ou Não de acordo.");
        }

        var texto = Normalizar(observacao);

        if (status == StatusValidacao.NaoDeAcordo && texto.Length == 0)
        {
            throw new GmudOperacaoInvalidaException("Explique por que não está de acordo.");
        }

        validador.RegistrarValidacao(status, texto.Length == 0 ? null : texto);

        var posicao = status == StatusValidacao.DeAcordo ? "De acordo" : "Não de acordo";
        RegistrarHistorico(ator.Id, PapelGmud.Validador, AcaoGmud.ValidacaoRegistrada, Status,
            texto.Length == 0 ? posicao : $"{posicao}: {texto}");
        MarcarAlteracao();

        if (status == StatusValidacao.NaoDeAcordo)
        {
            LimparValidacoes();
            MudarStatus(ator.Id, PapelGmud.Validador, StatusGmud.Rascunho, AcaoGmud.Devolvida, $"Não de acordo: {texto}");
            return;
        }

        if (Validadores.All(v => v.StatusValidacao == StatusValidacao.DeAcordo))
        {
            MudarStatus(ator.Id, PapelGmud.Validador, StatusGmud.Aprovada, AcaoGmud.Aprovada, "Todos os validadores De acordo.");
        }
    }

    public void Cancelar(Guid usuarioId, string? motivo)
    {
        ExigirUsuario(usuarioId == SolicitanteId, "Somente o solicitante pode cancelar a GMUD.");
        ExigirStatus("cancelar", StatusGmud.Rascunho, StatusGmud.EmValidacao, StatusGmud.Aprovada);

        var texto = Normalizar(motivo);

        if (texto.Length == 0)
        {
            throw new GmudOperacaoInvalidaException("Informe o motivo do cancelamento.");
        }

        MudarStatus(usuarioId, PapelGmud.Solicitante, StatusGmud.Cancelada, AcaoGmud.Cancelada, texto);
    }

    /// <summary>
    /// Inicia a janela. A normal precisa estar aprovada pelos validadores. A emergencial sai do rascunho,
    /// passa pelas regras de envio e recebe o código.
    /// </summary>
    public void IniciarExecucao(AtorGmud ator, string proximoCodigo)
    {
        ExigirUsuario(PodeOperarExecucao(ator),
            "Somente o responsável técnico ou um executor pode iniciar a execução.");

        if (Tipo == TipoGmud.Normal)
        {
            ExigirStatus("iniciar a execução", StatusGmud.Aprovada);
        }
        else
        {
            ExigirStatus("iniciar a execução", StatusGmud.Rascunho);
            ExigirRegras(GmudRegras.Envio(this));
            AtribuirCodigo(proximoCodigo);
        }

        InicioReal = DateTime.UtcNow;
        MudarStatus(ator.Id, PapelExecucao(ator.Id), StatusGmud.EmExecucao, AcaoGmud.ExecucaoIniciada, null);
    }

    public void RegistrarStatusPasso(AtorGmud ator, Guid passoId, StatusPassoGmud status)
    {
        ExigirUsuario(PodeOperarExecucao(ator),
            "Somente o responsável técnico ou um executor registra o status dos passos.");
        ExigirStatus("registrar o status de um passo", StatusGmud.EmExecucao);

        if (!Enum.IsDefined(status))
            throw new GmudOperacaoInvalidaException("Informe um status de passo válido.");

        var passo = Passos.FirstOrDefault(p => p.Id == passoId)
            ?? throw new GmudOperacaoInvalidaException("Passo não encontrado nesta GMUD.");

        passo.RegistrarStatus(status, ator.Id);
        MarcarAlteracao();
    }

    public void RegistrarEnvioComunicacao(AtorGmud ator, Guid comunicacaoId, bool enviada)
    {
        ExigirUsuario(ator.Id == SolicitanteId || PodeOperarExecucao(ator),
            "Somente o solicitante, o responsável técnico ou um executor registram as comunicações.");
        ExigirStatus("registrar uma comunicação", StatusGmud.Aprovada, StatusGmud.EmExecucao, StatusGmud.ValidacaoExecucao);

        var comunicacao = Comunicacoes.FirstOrDefault(c => c.Id == comunicacaoId)
            ?? throw new GmudOperacaoInvalidaException("Comunicação não encontrada nesta GMUD.");

        comunicacao.RegistrarEnvio(enviada, ator.Id);
        MarcarAlteracao();
    }

    /// <summary>
    /// Encerra a janela com fim real, resultado e observações. A GMUD segue para a validação da execução.
    /// </summary>
    public void EncerrarExecucao(AtorGmud ator, DateTime? fimReal, ResultadoGmud? resultado, string? observacoes)
    {
        ExigirUsuario(PodeOperarExecucao(ator),
            "Somente o responsável técnico ou um executor pode encerrar a execução.");
        ExigirStatus("encerrar a execução", StatusGmud.EmExecucao);

        if (resultado is { } valor && !Enum.IsDefined(valor))
            throw new GmudOperacaoInvalidaException("Informe um resultado de execução válido.");

        FimReal = ParaUtc(fimReal);
        Resultado = resultado;
        ObservacoesEncerramento = Normalizar(observacoes);

        ExigirRegras(GmudRegras.Encerramento(this));

        MudarStatus(ator.Id, PapelExecucao(ator.Id), StatusGmud.ValidacaoExecucao, AcaoGmud.ExecucaoEncerrada, null);
    }

    /// <summary>
    /// O validador comenta a execução, com ou sem ressalvas. Quando todos os validadores comentaram
    /// (e, na emergencial, um gerente aprovou), a GMUD é concluída.
    /// </summary>
    public void RegistrarAvaliacao(AtorGmud ator, StatusAvaliacao status, string? comentario)
    {
        var validador = ValidadorDo(ator, "a avaliação da execução");

        if (Status != StatusGmud.ValidacaoExecucao)
        {
            throw new GmudOperacaoInvalidaException(
                $"A execução é avaliada depois de encerrada. Status atual: {GmudTextos.Status(Status)}.");
        }

        if (status is not (StatusAvaliacao.SemRessalvas or StatusAvaliacao.ComRessalvas))
        {
            throw new GmudOperacaoInvalidaException("Escolha Sem ressalvas ou Com ressalvas.");
        }

        var texto = Normalizar(comentario);

        if (texto.Length == 0)
        {
            throw new GmudOperacaoInvalidaException("Comente como foi a execução.");
        }

        validador.RegistrarAvaliacao(status, texto);

        var posicao = status == StatusAvaliacao.SemRessalvas ? "Sem ressalvas" : "Com ressalvas";
        RegistrarHistorico(ator.Id, PapelGmud.Validador, AcaoGmud.AvaliacaoRegistrada, Status, $"{posicao}: {texto}");
        MarcarAlteracao();

        ConcluirSePronta(ator.Id, PapelGmud.Validador);
    }

    /// <summary>
    /// Aprovação posterior da GMUD emergencial por um gerente, durante a execução ou a validação da execução.
    /// </summary>
    public void AprovarEmergencial(AtorGmud ator, string? parecer)
    {
        ExigirUsuario(ator.Gerente, "Somente gerentes aprovam GMUD emergencial.");

        if (Tipo != TipoGmud.Emergencial)
        {
            throw new GmudOperacaoInvalidaException("A GMUD normal é aprovada pelos validadores.");
        }

        if (!AprovacaoPendente)
        {
            throw new GmudOperacaoInvalidaException(AprovadorId is null
                ? StatusInvalidoMensagem("aprovar")
                : "Esta GMUD emergencial já foi aprovada.");
        }

        ExigirRegras([GmudRegras.A01AprovadorDiferenteDoSolicitante(this, ator.Id)]);

        var comentario = Normalizar(parecer);

        AprovadorId = ator.Id;
        AprovadoEm = DateTime.UtcNow;
        ParecerAprovacao = comentario.Length == 0 ? null : comentario;

        RegistrarHistorico(ator.Id, PapelGmud.Gerente, AcaoGmud.Aprovada, Status,
            ParecerAprovacao ?? "Aprovação posterior da GMUD emergencial.");
        MarcarAlteracao();

        ConcluirSePronta(ator.Id, PapelGmud.Gerente);
    }

    /// <summary>
    /// Registra um problema percebido depois da conclusão. Qualquer usuário pode registrar,
    /// até <see cref="PrazoOcorrenciasDias"/> dias corridos após a conclusão.
    /// </summary>
    public GmudOcorrencia RegistrarOcorrencia(Guid usuarioId, TipoOcorrencia tipo, string? descricao, Guid? departamentoId, DateTime agora)
    {
        if (Status != StatusGmud.Concluida)
        {
            throw new GmudOperacaoInvalidaException("Ocorrências só podem ser registradas em GMUDs concluídas.");
        }

        if (!AceitaOcorrencias(agora))
        {
            throw new GmudOperacaoInvalidaException(
                $"O prazo de {PrazoOcorrenciasDias} dias para registrar ocorrências terminou. A GMUD está encerrada.");
        }

        var texto = Normalizar(descricao);

        if (texto.Length == 0)
        {
            throw new GmudOperacaoInvalidaException("Descreva a ocorrência.");
        }

        if (!Enum.IsDefined(tipo))
            throw new GmudOperacaoInvalidaException("Informe um tipo de ocorrência válido.");

        var ocorrencia = new GmudOcorrencia(usuarioId, tipo, texto, departamentoId);
        Ocorrencias.Add(ocorrencia);
        Versao++;

        return ocorrencia;
    }

    private void AplicarDados(DadosGmud dados)
    {
        var titulo = Normalizar(dados.Titulo);

        if (titulo.Length == 0)
        {
            throw new GmudOperacaoInvalidaException("Informe o título da GMUD.");
        }

        if (titulo.Length > TituloTamanhoMaximo)
        {
            throw new GmudOperacaoInvalidaException($"O título deve ter até {TituloTamanhoMaximo} caracteres.");
        }

        if (!Enum.IsDefined(dados.Tipo) || !Enum.IsDefined(dados.Prioridade) || !Enum.IsDefined(dados.Risco))
            throw new GmudOperacaoInvalidaException("Informe tipo, prioridade e nível de risco válidos.");

        foreach (var comunicacao in dados.Comunicacoes)
        {
            if (comunicacao is null ||
                (comunicacao.Canal is { } canal && !Enum.IsDefined(canal)) ||
                (comunicacao.Momento is { } momento && !Enum.IsDefined(momento)))
                throw new GmudOperacaoInvalidaException("Informe um canal e um momento de comunicação válidos.");
        }

        Titulo = titulo;
        Tipo = dados.Tipo;
        Prioridade = dados.Prioridade;
        OQueSeraFeito = Normalizar(dados.OQueSeraFeito);
        Justificativa = Normalizar(dados.Justificativa);
        ProtocolosIxc = NormalizarProtocolos(dados.ProtocolosIxc);
        AmbientesAfetados = NormalizarAmbientes(dados.AmbientesAfetados);
        Documentacoes = NormalizarDocumentacoes(dados.Documentacoes);

        HaveraIndisponibilidade = dados.HaveraIndisponibilidade;
        DuracaoIndisponibilidadeMinutos = dados.HaveraIndisponibilidade ? dados.DuracaoIndisponibilidadeMinutos : null;
        ImpactaClientes = dados.ImpactaClientes;
        QuantidadeClientes = dados.ImpactaClientes ? dados.QuantidadeClientes : null;
        ObservacaoClientes = dados.ImpactaClientes ? Normalizar(dados.ObservacaoClientes) : string.Empty;

        Risco = dados.Risco;
        RiscoExecucao = Normalizar(dados.RiscoExecucao);
        RiscoNaoImplementacao = Normalizar(dados.RiscoNaoImplementacao);

        InicioPrevisto = ParaUtc(dados.InicioPrevisto);
        FimPrevisto = ParaUtc(dados.FimPrevisto);
        Deadline = ParaUtc(dados.Deadline);
        DataAlternativa = ParaUtc(dados.DataAlternativa);

        PrecisaBackup = dados.PrecisaBackup;
        BackupResponsavel = dados.PrecisaBackup ? TextoCurto(dados.BackupResponsavel, "responsável pelo backup") : string.Empty;
        BackupEm = dados.PrecisaBackup ? ParaUtc(dados.BackupEm) : null;

        ResponsavelTecnicoId = dados.ResponsavelTecnicoId;
        RecursosNecessarios = Normalizar(dados.RecursosNecessarios);

        Executores.Clear();
        foreach (var usuarioId in (dados.ExecutorIds ?? []).Distinct())
        {
            Executores.Add(new GmudExecutor(usuarioId));
        }

        Validadores.Clear();
        foreach (var usuarioId in (dados.ValidadorIds ?? []).Distinct())
        {
            Validadores.Add(new GmudValidador(usuarioId));
        }

        GestoresEnvolvidos.Clear();
        foreach (var usuarioId in (dados.GestorIds ?? []).Distinct())
        {
            GestoresEnvolvidos.Add(new GmudGestorEnvolvido(usuarioId));
        }

        Passos.Clear();
        var ordemPasso = 1;
        foreach (var passo in dados.PassosExecucao)
        {
            Passos.Add(new GmudPasso(
                ordemPasso++,
                Normalizar(passo.Descricao),
                TextoCurto(passo.Responsavel, "responsável do passo"),
                passo.ResponsavelUsuarioId));
        }

        Comunicacoes.Clear();
        var ordem = 1;
        foreach (var comunicacao in dados.Comunicacoes)
        {
            Comunicacoes.Add(new GmudComunicacao(
                ordem++,
                TextoCurto(comunicacao.Parte, "parte a comunicar"),
                TextoCurto(comunicacao.Contato, "contato"),
                comunicacao.Canal,
                comunicacao.Momento,
                comunicacao.UsuarioId));
        }

        MarcarAlteracao();
    }

    private static string? ResumoAlteracoesAtribuicoes(
        DadosGmud dados,
        IEnumerable<Guid> gestoresAnteriores,
        IEnumerable<(string Responsavel, Guid? ResponsavelUsuarioId)> passosAnteriores)
    {
        var alteracoes = new List<string>();
        var anteriores = gestoresAnteriores.ToHashSet();
        var atuais = (dados.GestorIds ?? []).ToHashSet();
        var adicionados = atuais.Except(anteriores).Order().ToArray();
        var removidos = anteriores.Except(atuais).Order().ToArray();

        if (adicionados.Length > 0)
            alteracoes.Add($"Gestores envolvidos adicionados: {string.Join(", ", adicionados)}.");
        if (removidos.Length > 0)
            alteracoes.Add($"Gestores envolvidos removidos: {string.Join(", ", removidos)}.");

        var passosAntes = passosAnteriores.ToArray();
        var passosDepois = dados.PassosExecucao ?? [];
        for (var indice = 0; indice < Math.Max(passosAntes.Length, passosDepois.Count); indice++)
        {
            var antes = indice < passosAntes.Length ? passosAntes[indice] : default;
            var depois = indice < passosDepois.Count
                ? (Responsavel: Normalizar(passosDepois[indice].Responsavel), passosDepois[indice].ResponsavelUsuarioId)
                : default;

            if (antes == depois)
                continue;

            var anterior = indice < passosAntes.Length ? DescreverResponsavel(antes.Responsavel, antes.ResponsavelUsuarioId) : "não definido";
            var atual = indice < passosDepois.Count ? DescreverResponsavel(depois.Responsavel, depois.ResponsavelUsuarioId) : "removido";
            alteracoes.Add($"Responsável do passo {indice + 1}: {anterior} → {atual}.");
        }

        return alteracoes.Count == 0 ? null : string.Join(" ", alteracoes);
    }

    private static string DescreverResponsavel(string? responsavel, Guid? usuarioId) =>
        usuarioId is { } id
            ? $"{Normalizar(responsavel)} (usuário {id})"
            : string.IsNullOrWhiteSpace(responsavel) ? "não definido" : $"\"{Normalizar(responsavel)}\" (externo)";

    private void RegistrarHistoricoAtribuicoes(Guid usuarioId, string? comentario, StatusGmud? statusAnterior)
    {
        if (!string.IsNullOrWhiteSpace(comentario))
        {
            RegistrarHistorico(usuarioId, PapelGmud.Solicitante, AcaoGmud.AtribuicoesAlteradas, statusAnterior, comentario);
        }
    }

    private void MarcarAlteracao()
    {
        AtualizadoEm = DateTime.UtcNow;
        Versao++;
    }

    private void AtribuirCodigo(string proximoCodigo)
    {
        if (Codigo is not null)
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(proximoCodigo))
        {
            throw new GmudOperacaoInvalidaException("Código da GMUD não informado.");
        }

        Codigo = proximoCodigo;
    }

    private GmudValidador ValidadorDo(AtorGmud ator, string registro)
    {
        if (ator.Id == SolicitanteId)
        {
            throw new UnauthorizedAccessException($"O solicitante não registra {registro} da própria GMUD.");
        }

        if (PodeOperarExecucao(ator))
        {
            throw new UnauthorizedAccessException($"Quem executa a GMUD não registra {registro}.");
        }

        ExigirUsuario(PodeValidar(ator), $"Somente os validadores apontados na GMUD, com perfil Editor ou Admin, registram {registro}.");

        return Validadores.First(v => v.UsuarioId == ator.Id);
    }

    private void LimparValidacoes()
    {
        foreach (var validador in Validadores)
        {
            validador.LimparValidacao();
        }
    }

    private void ConcluirSePronta(Guid usuarioId, PapelGmud papel)
    {
        if (Status != StatusGmud.ValidacaoExecucao || GmudRegras.Conclusao(this).Any(r => r.Bloqueia))
        {
            return;
        }

        ConcluidaEm = DateTime.UtcNow;
        MudarStatus(usuarioId, papel, StatusGmud.Concluida, AcaoGmud.Concluida, "Todos os validadores comentaram a execução.");
    }

    private PapelGmud PapelExecucao(Guid usuarioId) =>
        usuarioId == ResponsavelTecnicoId ? PapelGmud.ResponsavelTecnico : PapelGmud.Executor;

    private void MudarStatus(Guid usuarioId, PapelGmud papel, StatusGmud novoStatus, AcaoGmud acao, string? comentario)
    {
        var anterior = Status;
        Status = novoStatus;
        MarcarAlteracao();
        RegistrarHistorico(usuarioId, papel, acao, anterior, comentario);
    }

    private void RegistrarHistorico(Guid usuarioId, PapelGmud papel, AcaoGmud acao, StatusGmud? statusAnterior, string? comentario)
    {
        Historico.Add(new GmudHistorico(usuarioId, papel, acao, statusAnterior, Status, comentario));
    }

    private void ExigirStatus(string operacao, params StatusGmud[] permitidos)
    {
        if (!permitidos.Contains(Status))
        {
            throw new GmudOperacaoInvalidaException(StatusInvalidoMensagem(operacao));
        }
    }

    private string StatusInvalidoMensagem(string operacao) =>
        $"Não é possível {operacao} uma GMUD com status {GmudTextos.Status(Status)}.";

    private static void ExigirUsuario(bool permitido, string mensagem)
    {
        if (!permitido)
        {
            throw new UnauthorizedAccessException(mensagem);
        }
    }

    private static void ExigirRegras(IReadOnlyList<RegraResultado> regras)
    {
        if (regras.Any(r => r.Bloqueia))
        {
            throw new GmudRegraException(regras);
        }
    }

    private static string Normalizar(string? texto) => texto?.Trim() ?? string.Empty;

    private static List<string> NormalizarProtocolos(IEnumerable<string>? protocolos)
    {
        var lista = (protocolos ?? [])
            .Select(Normalizar)
            .Where(p => p.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (lista.Any(p => p.Length > ProtocoloTamanhoMaximo))
        {
            throw new GmudOperacaoInvalidaException($"Cada protocolo IXC deve ter até {ProtocoloTamanhoMaximo} caracteres.");
        }

        return lista;
    }

    /// <summary>
    /// Aceita só endereços absolutos http ou https, para que o link aberto no detalhe não execute código.
    /// </summary>
    private static List<string> NormalizarDocumentacoes(IEnumerable<string>? documentacoes)
    {
        var lista = (documentacoes ?? [])
            .Select(Normalizar)
            .Where(d => d.Length > 0)
            .Distinct(StringComparer.Ordinal)
            .ToList();

        foreach (var documentacao in lista)
        {
            if (documentacao.Length > DocumentacaoTamanhoMaximo)
            {
                throw new GmudOperacaoInvalidaException($"Cada link de documentação deve ter até {DocumentacaoTamanhoMaximo} caracteres.");
            }

            if (!Uri.TryCreate(documentacao, UriKind.Absolute, out var uri) || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
            {
                throw new GmudOperacaoInvalidaException($"Link de documentação inválido: {documentacao}. Use um endereço que comece com http:// ou https://.");
            }
        }

        return lista;
    }

    private static List<string> NormalizarAmbientes(IEnumerable<string>? ambientes)
    {
        var escolhidos = (ambientes ?? []).Select(Normalizar).Where(a => a.Length > 0).ToHashSet(StringComparer.Ordinal);
        // The original options preserve their presentation order, followed by options added to the catalog.
        return AmbientesGmud.Todos.Where(escolhidos.Remove).Concat(escolhidos.Order(StringComparer.Ordinal)).ToList();
    }

    private static string TextoCurto(string? texto, string campo)
    {
        var valor = Normalizar(texto);

        if (valor.Length > TextoCurtoTamanhoMaximo)
        {
            throw new GmudOperacaoInvalidaException($"O campo {campo} deve ter até {TextoCurtoTamanhoMaximo} caracteres.");
        }

        return valor;
    }

    /// <summary>
    /// As datas são guardadas em UTC. Valores sem fuso são tratados como UTC.
    /// </summary>
    private static DateTime? ParaUtc(DateTime? data) => data?.Kind switch
    {
        DateTimeKind.Utc => data,
        DateTimeKind.Local => data.Value.ToUniversalTime(),
        _ => data is null ? null : DateTime.SpecifyKind(data.Value, DateTimeKind.Utc)
    };
}
