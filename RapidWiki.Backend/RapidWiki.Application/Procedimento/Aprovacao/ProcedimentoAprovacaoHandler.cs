using RapidWiki.Application.Atividades;
using RapidWiki.Application.Avisos;
using RapidWiki.Application.Versoes;
using MediatR;
using RapidWiki.Application.Common.Authorization;
using RapidWiki.Application.Communication;
using RapidWiki.Application.Exceptions;
using RapidWiki.Application.Interfaces;
using RapidWiki.Domain.Entities;
using RapidWiki.Domain.Enums;

namespace RapidWiki.Application.ProcedimentoAprovacoes;

public sealed class ProcedimentoAprovacaoHandler(ICurrentUser usuario, IProcedimentoRepository procedimentos,
    IProcedimentoRascunhoRepository rascunhos, IDepartamentoRepository departamentos,
    IProcedimentoAprovacaoRepository aprovacoes, ICommunicationOutbox outbox, IUnitOfWork unitOfWork, IVersoesPublicadas versoes,
    IAtividadesConteudo atividades, IAvisoAutomatico avisos)
    : IRequestHandler<ConsultarAprovacaoProcedimento, EstadoAprovacaoProcedimento>,
      IRequestHandler<EnviarProcedimento, EstadoAprovacaoProcedimento>,
      IRequestHandler<DecidirAprovacaoProcedimento, EstadoAprovacaoProcedimento>,
      IRequestHandler<PublicarProcedimentoAprovado>
{
    public async Task<EstadoAprovacaoProcedimento> Handle(ConsultarAprovacaoProcedimento request, CancellationToken ct) =>
        Projetar(await CarregarAsync(request.Id, ct));

    public Task<EstadoAprovacaoProcedimento> Handle(EnviarProcedimento request, CancellationToken ct) =>
        aprovacoes.ExecutarAsync(request.Id, async () =>
        {
            var estado = await CarregarAsync(request.Id, ct, Permissions.Procedimentos.Atualizar);
            ExigirVersao(estado, request.Versao);
            if (!Projetar(estado).PodeEnviar)
                throw new ConflictException("O procedimento não tem um rascunho disponível para envio.");

            var agora = DateTime.UtcNow;
            estado.Procedimento.RegistrarAlteracaoDeRevisao();
            var submissao = new ProcedimentoAprovacao(request.Id, estado.Procedimento.Versao, usuario.Id, agora);
            var editorId = estado.Rascunho?.EditorId ?? estado.Procedimento.AtualizadoPorId ?? estado.Procedimento.AutorId;
            if (editorId == usuario.Id && estado.Gestores.TryGetValue(usuario.Id, out var gestor))
            {
                var automaticas = estado.Departamentos.Where(d => gestor.Departamentos.Contains(d.Id)).Select(d => d.Id);
                submissao.Aprovar(automaticas, gestor.UsuarioId, gestor.RoleId, gestor.Selo, true, agora);
            }
            aprovacoes.Adicionar(submissao);
            var contexto = ContextoAtividade.De(estado.Procedimento, estado.Rascunho);
            await atividades.RegistrarAsync(contexto, usuario.Id, AcaoAtividade.EnvioAprovacao, ct,
                new(AprovacaoId: submissao.Id), ocorridoEm: agora);
            if (submissao.Aprovacoes.Count > 0)
                await atividades.RegistrarAsync(contexto, usuario.Id, AcaoAtividade.Aprovacao, ct,
                    new(AprovacaoId: submissao.Id, Automatica: true, DepartamentosAprovados: submissao.Aprovacoes.Count),
                    ocorridoEm: agora);
            var pendentes = estado.Departamentos.Select(d => d.Id)
                .Except(submissao.Aprovacoes.Select(a => a.DepartamentoId)).ToHashSet();
            var destinatarios = estado.Gestores.Values.Where(g => g.Departamentos.Overlaps(pendentes))
                .Select(g => g.UsuarioId).Append(usuario.Id);
            outbox.Registrar(request.Id, ProcedimentoComunicacao.Solicitacao, "Revisão de procedimento enviada",
                "Consulte a revisão e a situação das aprovações por departamento.", destinatarios);
            if (submissao.Aprovacoes.Count > 0)
                outbox.Registrar(request.Id, ProcedimentoComunicacao.Decisao, "Aprovação automática de procedimento",
                    "Os departamentos representados pelo autor da revisão foram aprovados.",
                    [submissao.SolicitanteId, estado.Procedimento.AutorId]);
            await unitOfWork.SaveChangesAsync();
            return Projetar(estado with { Submissao = submissao });
        }, ct);

    public Task<EstadoAprovacaoProcedimento> Handle(DecidirAprovacaoProcedimento request, CancellationToken ct) =>
        aprovacoes.ExecutarAsync(request.Id, async () =>
        {
            var estado = await CarregarAsync(request.Id, ct, Permissions.Procedimentos.Aprovar);
            ExigirVersao(estado, request.Versao);
            if (!estado.Gestores.TryGetValue(usuario.Id, out var gestor))
                throw new UnauthorizedAccessException("Você não representa um departamento autorizado nesta revisão.");
            if (estado.Submissao is not { ReprovadoEm: null } submissao)
                throw new ConflictException("A revisão não está em aprovação.");

            var vigentes = AprovacoesVigentes(estado);
            var pendentes = estado.Departamentos.Select(d => d.Id)
                .Where(id => gestor.Departamentos.Contains(id) && !vigentes.ContainsKey(id)).ToArray();
            if (pendentes.Length == 0)
                throw new ConflictException("Você não tem departamentos pendentes nesta revisão.");

            var agora = DateTime.UtcNow;
            if (request.Aprovar)
                submissao.Aprovar(pendentes, gestor.UsuarioId, gestor.RoleId, gestor.Selo, false, agora);
            else
            {
                var parecer = request.Parecer?.Trim();
                if (parecer is not { Length: > 0 and <= 2000 })
                    throw new ArgumentException("Informe um parecer de até 2.000 caracteres.");
                submissao.Reprovar(gestor.UsuarioId, parecer, agora);
            }

            estado.Procedimento.RegistrarAlteracaoDeRevisao();
            submissao.RegistrarDecisao(estado.Procedimento.Versao);
            await atividades.RegistrarAsync(ContextoAtividade.De(estado.Procedimento, estado.Rascunho), usuario.Id,
                request.Aprovar ? AcaoAtividade.Aprovacao : AcaoAtividade.Reprovacao, ct,
                new(AprovacaoId: submissao.Id, Automatica: request.Aprovar ? false : null,
                    DepartamentosAprovados: request.Aprovar ? pendentes.Length : null), ocorridoEm: agora);
            outbox.Registrar(request.Id, ProcedimentoComunicacao.Decisao,
                request.Aprovar ? "Aprovação de procedimento registrada" : "Revisão de procedimento reprovada",
                "Consulte o andamento e o parecer na revisão do procedimento.",
                [submissao.SolicitanteId, estado.Procedimento.AutorId]);
            await unitOfWork.SaveChangesAsync();
            return Projetar(estado);
        }, ct);

    public async Task Handle(PublicarProcedimentoAprovado request, CancellationToken ct)
    {
        await aprovacoes.ExecutarAsync(request.Id, async () =>
        {
            var estado = await CarregarAsync(request.Id, ct, Permissions.Procedimentos.Atualizar);
            ExigirVersao(estado, request.Versao);
            if (!estado.PodeMudarDepartamentos)
                throw new UnauthorizedAccessException("Você não possui acesso aos departamentos alterados.");
            if (!Projetar(estado).PodePublicar)
                throw new ConflictException("A revisão precisa de aprovação vigente em todos os departamentos.");

            var procedimento = estado.Procedimento;
            var rascunho = estado.Rascunho;
            var revisaoId = ContextoAtividade.De(procedimento, rascunho).RevisaoId;
            var departamentosAnteriores = procedimento.Departamentos.Select(d => d.Id).ToHashSet();
            var jaPublicado = procedimento.Status == StatusProcedimento.Publicado;
            procedimento.Atualizar(rascunho?.Titulo ?? procedimento.Titulo, rascunho?.Descricao ?? procedimento.Descricao,
                rascunho?.Conteudo ?? procedimento.Conteudo, StatusProcedimento.Publicado, estado.Departamentos, usuario.Id);
            if (rascunho is not null)
                rascunhos.Delete(rascunho);
            estado.Submissao?.RegistrarPublicacao(procedimento.AtualizadoEm);
            procedimento.RegistrarPublicacao();
            var contexto = ContextoAtividade.De(procedimento) with { RevisaoId = revisaoId };
            await DadosAntesDaEdicao.RegistrarDepartamentosAsync(atividades, contexto, usuario.Id,
                departamentosAnteriores, ct);
            await atividades.RegistrarAsync(contexto, usuario.Id, AcaoAtividade.Publicacao, ct, exigeEdicao: false);
            var aprovacao = estado.Submissao is { } rodada
                ? new AprovacaoDaVersao(rodada.Id, rodada.Versao, rodada.SolicitanteId, rodada.SolicitadoEm,
                    AprovacoesVigentes(estado).Values.Select(d => new DecisaoDaVersao(d.DepartamentoId,
                        d.GestorId, d.RoleId, d.Selo, d.Automatica, d.DecididoEm)).ToArray())
                : null;
            await versoes.RegistrarAsync(new(procedimento, usuario.Id, procedimento.AtualizadoEm), ct, aprovacao);
            await avisos.RegistrarAsync(RecursoAviso.Procedimento, procedimento.Id, procedimento, ContentAccess.From(usuario),
                jaPublicado, ct);
            await unitOfWork.SaveChangesAsync();
            return Unit.Value;
        }, ct);
    }

    private async Task<Estado> CarregarAsync(Guid id, CancellationToken ct, string? permissao = null)
    {
        var acesso = ContentAccess.From(usuario);
        if (permissao is not null && await aprovacoes.AcessoAsync(acesso.Id, permissao, ct) != acesso)
            throw new UnauthorizedAccessException("A permissão atual não permite operar esta revisão.");

        var procedimento = await procedimentos.GetByIdForUpdateAsync(id, acesso, ct);
        var rascunho = procedimento?.Rascunho;
        var somenteAprovacao = procedimento is null ||
            rascunho is not null && await rascunhos.GetByProcedimentoIdByUserAsync(id, acesso, ct) is null;
        if (somenteAprovacao)
        {
            if (permissao == Permissions.Procedimentos.Atualizar ||
                !usuario.HasPermission(Permissions.Procedimentos.Aprovar) ||
                !usuario.HasPermission(Permissions.Procedimentos.ConsultarEdicao) ||
                await rascunhos.ObterParaAprovacaoAsync(id, acesso, ct) is not { } revisao)
                throw new KeyNotFoundException("Procedimento ou revisão indisponível.");

            rascunho = revisao;
            procedimento = revisao.Procedimento;
        }
        if (procedimento is null)
            throw new KeyNotFoundException("Procedimento não encontrado.");

        var temRascunho = rascunho is not null || procedimento.Status == StatusProcedimento.Rascunho;
        var departamentosDaRevisao = temRascunho ? (rascunho?.Departamentos ?? procedimento.Departamentos).ToArray() : [];
        if (!temRascunho)
            return new(procedimento, rascunho, departamentosDaRevisao, null, new Dictionary<Guid, GestorDaRevisao>(), false, false);

        var escopo = acesso.Global ? null : (await departamentos.GetByUserAsync(acesso.Id, false, ct))
            .Select(d => d.Id).ToHashSet();
        var ids = departamentosDaRevisao.Select(d => d.Id).ToHashSet();
        var gestores = (await aprovacoes.GestoresAsync(ids, ct))
            .Where(g => new ContentAccess(g.UsuarioId, ContentAccess.Gestor).PodeEditarConteudo(procedimento))
            .ToDictionary(g => g.UsuarioId);
        return new(procedimento, rascunho, departamentosDaRevisao,
            await aprovacoes.ObterAsync(id, procedimento.Versao, ct), gestores,
            !somenteAprovacao && acesso.PodeAlterarDepartamentos(escopo, procedimento.Departamentos, ids), somenteAprovacao);
    }

    private EstadoAprovacaoProcedimento Projetar(Estado estado)
    {
        var vigentes = AprovacoesVigentes(estado);
        var departamentos = estado.Departamentos.OrderBy(d => d.Nome)
            .Select(d => new DepartamentoEmAprovacao(d.Id, d.Nome, vigentes.ContainsKey(d.Id),
                vigentes.GetValueOrDefault(d.Id)?.Automatica == true)).ToArray();
        var situacao = estado switch
        {
            { Departamentos.Length: 0 } => SituacaoAprovacaoProcedimento.SemRascunho,
            { Submissao: null } => SituacaoAprovacaoProcedimento.Rascunho,
            { Submissao.ReprovadoEm: not null } => SituacaoAprovacaoProcedimento.Reprovada,
            _ when departamentos.All(d => d.Aprovado) => SituacaoAprovacaoProcedimento.Aprovada,
            _ => SituacaoAprovacaoProcedimento.EmAprovacao
        };

        var podeAtualizar = !estado.SomenteAprovacao && usuario.HasPermission(Permissions.Procedimentos.Atualizar);
        return new(estado.Procedimento.Versao, situacao, estado.Submissao?.Parecer, departamentos,
            podeAtualizar && situacao is SituacaoAprovacaoProcedimento.Rascunho or SituacaoAprovacaoProcedimento.Reprovada,
            situacao == SituacaoAprovacaoProcedimento.EmAprovacao && estado.Gestores.TryGetValue(usuario.Id, out var gestor) &&
                departamentos.Any(d => !d.Aprovado && gestor.Departamentos.Contains(d.Id)),
            podeAtualizar && estado.PodeMudarDepartamentos && departamentos.Length != 0 &&
                (usuario.IsInRole(Roles.Admin) || situacao == SituacaoAprovacaoProcedimento.Aprovada));
    }

    private static IReadOnlyDictionary<Guid, ProcedimentoAprovacaoDepartamento> AprovacoesVigentes(Estado estado) =>
        estado.Submissao is not { ReprovadoEm: null } submissao
            ? new Dictionary<Guid, ProcedimentoAprovacaoDepartamento>()
            : submissao.Aprovacoes.Where(a => estado.Gestores.TryGetValue(a.GestorId, out var gestor) &&
                gestor.RoleId == a.RoleId && gestor.Selo == a.Selo && gestor.Departamentos.Contains(a.DepartamentoId))
                .GroupBy(a => a.DepartamentoId).ToDictionary(g => g.Key, g => g.MaxBy(a => a.DecididoEm)!);

    private static void ExigirVersao(Estado estado, long versao)
    {
        if (estado.Procedimento.Versao != versao)
            throw new ConflictException("A revisão foi alterada. Recarregue antes de continuar.");
    }

    private sealed record Estado(Procedimento Procedimento, ProcedimentoRascunho? Rascunho,
        Departamento[] Departamentos, ProcedimentoAprovacao? Submissao,
        IReadOnlyDictionary<Guid, GestorDaRevisao> Gestores, bool PodeMudarDepartamentos, bool SomenteAprovacao);
}
