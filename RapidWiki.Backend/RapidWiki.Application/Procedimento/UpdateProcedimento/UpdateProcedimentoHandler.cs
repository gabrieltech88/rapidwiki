using RapidWiki.Application.Atividades;
using RapidWiki.Application.ProcedimentoAprovacoes;
using RapidWiki.Application.Versoes;
using RapidWiki.Application.Exceptions;
using RapidWiki.Application.Avisos;
using RapidWiki.Application.Common.Authorization;
using MediatR;
using RapidWiki.Application.Interfaces;
using RapidWiki.Domain.Entities;
using RapidWiki.Domain.Enums;

namespace RapidWiki.Application.UpdateProcedimento;

public class UpdateProcedimentoHandler : IRequestHandler<UpdateProcedimentoRequest, Guid>
{
    private readonly ICurrentUser _currentUser;
    private readonly IImagemProcedimento _imagens;
    private readonly IAvisoAutomatico _avisos;
    private readonly IVersoesPublicadas _versoes;
    private readonly IAtividadesConteudo _atividades;
    private readonly IProcedimentoRepository _procedimentoRepository;
    private readonly IProcedimentoRascunhoRepository _procedimentoRascunhoRepository;
    private readonly IDepartamentoRepository _departamentoRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IProcedimentoAprovacaoRepository _aprovacoes;

    public UpdateProcedimentoHandler(ICurrentUser currentUser, IImagemProcedimento imagens, IAvisoAutomatico avisos,
        IVersoesPublicadas versoes, IAtividadesConteudo atividades, IProcedimentoRepository procedimentoRepository,
        IProcedimentoRascunhoRepository procedimentoRascunhoRepository, IDepartamentoRepository departamentoRepository,
        IUnitOfWork unitOfWork, IProcedimentoAprovacaoRepository aprovacoes)
    {
        _currentUser = currentUser;
        _imagens = imagens;
        _avisos = avisos;
        _versoes = versoes;
        _atividades = atividades;
        _procedimentoRepository = procedimentoRepository;
        _procedimentoRascunhoRepository = procedimentoRascunhoRepository;
        _departamentoRepository = departamentoRepository;
        _unitOfWork = unitOfWork;
        _aprovacoes = aprovacoes;
    }

    public Task<Guid> Handle(UpdateProcedimentoRequest request, CancellationToken cancellationToken) =>
        _aprovacoes.ExecutarAsync(request.Id, () => AtualizarAsync(request, cancellationToken), cancellationToken);

    private async Task<Guid> AtualizarAsync(UpdateProcedimentoRequest request, CancellationToken cancellationToken)
    {
        var acesso = ContentAccess.From(_currentUser);
        if (await _aprovacoes.AcessoAsync(acesso.Id, Permissions.Procedimentos.Atualizar, cancellationToken) != acesso)
            throw new UnauthorizedAccessException("A permissão atual não permite editar o procedimento.");

        if (request.Status is not (StatusProcedimento.Rascunho or StatusProcedimento.Publicado))
            throw new ArgumentException("Status do procedimento inválido.");
        if (request.Status == StatusProcedimento.Publicado && !acesso.Global)
            throw new UnauthorizedAccessException("Publique a versão aprovada pelo fluxo de revisão.");

        var procedimento = await _procedimentoRepository.GetByIdForUpdateAsync(request.Id, acesso, cancellationToken);

        if (procedimento is null || procedimento.Status == StatusProcedimento.Publicado &&
            !_currentUser.HasPermission(Permissions.Procedimentos.Consultar))
        {
            throw new KeyNotFoundException("Procedimento não encontrado.");
        }

        if (procedimento.Status == StatusProcedimento.Publicado && request.Status == StatusProcedimento.Publicado)
            throw new UnauthorizedAccessException("Publique a versão aprovada pelo fluxo de revisão.");

        if (request.Versao != procedimento.Versao)
            throw new ConflictException("O procedimento foi alterado. Recarregue antes de salvar.");

        var departamentosIds = request.DepartamentosIds.Distinct().ToList();

        if (departamentosIds.Count == 0)
        {
            throw new ArgumentException("Selecione pelo menos um departamento.");
        }

        var revisao = procedimento.Rascunho;
        if (revisao is not null &&
            await _procedimentoRascunhoRepository.GetByProcedimentoIdByUserAsync(request.Id, acesso, cancellationToken) is null)
            throw new KeyNotFoundException("Rascunho não encontrado.");

        var escopo = acesso.Global ? null : (await _departamentoRepository.GetByUserAsync(
            acesso.Id, false, cancellationToken)).Select(d => d.Id).ToHashSet();
        var atuais = revisao?.Departamentos ?? procedimento.Departamentos;
        var mesmosDepartamentos = departamentosIds.ToHashSet().SetEquals(atuais.Select(d => d.Id));
        if (!mesmosDepartamentos && (!acesso.PodeEditarConteudo(procedimento) ||
            !acesso.PodeAlterarDepartamentos(escopo, atuais, departamentosIds)))
            throw new UnauthorizedAccessException("Você não possui acesso aos departamentos alterados.");

        if (request.Status == StatusProcedimento.Rascunho &&
            (revisao is not null || procedimento.Status == StatusProcedimento.Rascunho) &&
            request.Titulo == (revisao?.Titulo ?? procedimento.Titulo) &&
            request.Descricao == (revisao?.Descricao ?? procedimento.Descricao) &&
            request.Conteudo == (revisao?.Conteudo ?? procedimento.Conteudo) &&
            mesmosDepartamentos)
            return procedimento.Id;

        var anteriores = new DadosAntesDaEdicao(revisao?.Titulo ?? procedimento.Titulo,
            revisao?.Descricao ?? procedimento.Descricao, atuais.Select(d => d.Id).ToHashSet(),
            revisao?.Conteudo ?? procedimento.Conteudo);

        await _imagens.VincularAsync(procedimento.Id, request.Conteudo, procedimento.Conteudo,
            revisao?.Conteudo, cancellationToken);

        var departamentos = new List<Departamento>();

        foreach (var departamentoId in departamentosIds)
        {
            var departamento = await _departamentoRepository.GetByIdAsync(departamentoId);

            if (departamento is null)
            {
                throw new KeyNotFoundException($"Departamento {departamentoId} não encontrado.");
            }

            departamentos.Add(departamento);
        }

        if (procedimento.Status == StatusProcedimento.Publicado && request.Status == StatusProcedimento.Rascunho)
        {
            var rascunho = revisao;

            if (rascunho is null)
            {
                rascunho = new ProcedimentoRascunho(
                    procedimento,
                    request.Titulo,
                    request.Descricao,
                    request.Conteudo,
                    departamentos,
                    acesso.Id
                );

                await _procedimentoRascunhoRepository.CreateAsync(rascunho, cancellationToken);
            }
            else
            {
                rascunho.Atualizar(
                    request.Titulo,
                    request.Descricao,
                    request.Conteudo,
                    departamentos,
                    acesso.Id
                );
            }

            procedimento.RegistrarAlteracaoDeRevisao();
            var contexto = ContextoAtividade.De(procedimento, rascunho);
            if (revisao is null)
                await _atividades.RegistrarAsync(contexto, acesso.Id, AcaoAtividade.InicioRevisao, cancellationToken);
            await anteriores.RegistrarAlteracoesAsync(_atividades, contexto, acesso.Id,
                request.Titulo, request.Descricao, cancellationToken, request.Conteudo);
            await _unitOfWork.SaveChangesAsync();

            return procedimento.Id;
        }

        if (procedimento.Status == StatusProcedimento.Rascunho && request.Status == StatusProcedimento.Rascunho)
        {
            procedimento.Atualizar(
                request.Titulo,
                request.Descricao,
                request.Conteudo,
                StatusProcedimento.Rascunho,
                departamentos,
                acesso.Id
            );

            await anteriores.RegistrarAlteracoesAsync(_atividades, ContextoAtividade.De(procedimento), acesso.Id,
                request.Titulo, request.Descricao, cancellationToken, request.Conteudo);
            await _unitOfWork.SaveChangesAsync();

            return procedimento.Id;
        }

        if (request.Status == StatusProcedimento.Publicado)
        {
            var revisaoId = ContextoAtividade.De(procedimento, revisao).RevisaoId;
            anteriores = anteriores with { Departamentos = procedimento.Departamentos.Select(d => d.Id).ToHashSet() };
            procedimento.Atualizar(
                request.Titulo,
                request.Descricao,
                request.Conteudo,
                StatusProcedimento.Publicado,
                departamentos,
                acesso.Id
            );

            procedimento.RegistrarPublicacao();
            var contexto = ContextoAtividade.De(procedimento) with { RevisaoId = revisaoId };
            await anteriores.RegistrarAlteracoesAsync(_atividades, contexto, acesso.Id,
                request.Titulo, request.Descricao, cancellationToken, request.Conteudo);
            await _atividades.RegistrarAsync(contexto, acesso.Id, AcaoAtividade.Publicacao, cancellationToken,
                exigeEdicao: false);
            await _versoes.RegistrarAsync(new(procedimento, acesso.Id, procedimento.AtualizadoEm), cancellationToken);
            await _avisos.RegistrarAsync(RecursoAviso.Procedimento, procedimento.Id, procedimento, acesso,
                false, cancellationToken);
            await _unitOfWork.SaveChangesAsync();

            return procedimento.Id;
        }

        throw new ArgumentException("Status do procedimento inválido.");
    }
}