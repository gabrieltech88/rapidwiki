using RapidWiki.Application.Atividades;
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

    public UpdateProcedimentoHandler(ICurrentUser currentUser, IImagemProcedimento imagens, IAvisoAutomatico avisos,
        IVersoesPublicadas versoes, IAtividadesConteudo atividades, IProcedimentoRepository procedimentoRepository,
        IProcedimentoRascunhoRepository procedimentoRascunhoRepository, IDepartamentoRepository departamentoRepository,
        IUnitOfWork unitOfWork)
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
    }

    public async Task<Guid> Handle(UpdateProcedimentoRequest request, CancellationToken cancellationToken)
    {
        var acesso = ContentAccess.From(_currentUser);
        if (request.Status is not (StatusProcedimento.Rascunho or StatusProcedimento.Publicado))
            throw new ArgumentException("Status do procedimento inválido.");
        if (request.Status == StatusProcedimento.Publicado && !acesso.Global)
            throw new UnauthorizedAccessException("Publique a versão aprovada pelo fluxo de revisão.");

        var procedimento = await _procedimentoRepository.GetByIdForUpdateAsync(request.Id, acesso, cancellationToken);

        if (procedimento is null)
        {
            throw new KeyNotFoundException("Procedimento não encontrado.");
        }

        if (request.Versao.HasValue && request.Versao != procedimento.Versao)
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
        if (!acesso.PodeAlterarDepartamentos(escopo, revisao?.Departamentos ?? procedimento.Departamentos, departamentosIds) ||
            request.Status == StatusProcedimento.Publicado &&
            !acesso.PodeAlterarDepartamentos(escopo, procedimento.Departamentos, departamentosIds))
            throw new UnauthorizedAccessException("Você não possui acesso aos departamentos alterados.");

        var jaPublicado = procedimento.Status == StatusProcedimento.Publicado;
        if (jaPublicado && request.Status == StatusProcedimento.Publicado && revisao is null &&
            request.Titulo == procedimento.Titulo && request.Descricao == procedimento.Descricao &&
            request.Conteudo == procedimento.Conteudo &&
            departamentosIds.ToHashSet().SetEquals(procedimento.Departamentos.Select(d => d.Id)))
            return procedimento.Id;

        var atuais = revisao?.Departamentos ?? procedimento.Departamentos;
        if (request.Status == StatusProcedimento.Rascunho &&
            (revisao is not null || procedimento.Status == StatusProcedimento.Rascunho) &&
            request.Titulo == (revisao?.Titulo ?? procedimento.Titulo) &&
            request.Descricao == (revisao?.Descricao ?? procedimento.Descricao) &&
            request.Conteudo == (revisao?.Conteudo ?? procedimento.Conteudo) &&
            departamentosIds.ToHashSet().SetEquals(atuais.Select(d => d.Id)))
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

            var rascunho = revisao;

            if (rascunho is not null)
            {
                _procedimentoRascunhoRepository.Delete(rascunho);
            }

            procedimento.RegistrarPublicacao();
            var contexto = ContextoAtividade.De(procedimento) with { RevisaoId = revisaoId };
            await anteriores.RegistrarAlteracoesAsync(_atividades, contexto, acesso.Id,
                request.Titulo, request.Descricao, cancellationToken, request.Conteudo);
            await _atividades.RegistrarAsync(contexto, acesso.Id, AcaoAtividade.Publicacao, cancellationToken,
                exigeEdicao: false);
            await _versoes.RegistrarAsync(new(procedimento, acesso.Id, procedimento.AtualizadoEm), cancellationToken);
            await _avisos.RegistrarAsync(RecursoAviso.Procedimento, procedimento.Id, procedimento, acesso,
                jaPublicado, cancellationToken);
            await _unitOfWork.SaveChangesAsync();

            return procedimento.Id;
        }

        throw new ArgumentException("Status do procedimento inválido.");
    }
}