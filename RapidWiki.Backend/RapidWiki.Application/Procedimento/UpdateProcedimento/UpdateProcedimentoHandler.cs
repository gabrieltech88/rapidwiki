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
    private readonly IProcedimentoRepository _procedimentoRepository;
    private readonly IProcedimentoRascunhoRepository _procedimentoRascunhoRepository;
    private readonly IDepartamentoRepository _departamentoRepository;
    private readonly IUnitOfWork _unitOfWork;

    public UpdateProcedimentoHandler(ICurrentUser currentUser, IImagemProcedimento imagens, IProcedimentoRepository procedimentoRepository, IProcedimentoRascunhoRepository procedimentoRascunhoRepository, IDepartamentoRepository departamentoRepository, IUnitOfWork unitOfWork)
    {
        _currentUser = currentUser;
        _imagens = imagens;
        _procedimentoRepository = procedimentoRepository;
        _procedimentoRascunhoRepository = procedimentoRascunhoRepository;
        _departamentoRepository = departamentoRepository;
        _unitOfWork = unitOfWork;
    }

    public async Task<Guid> Handle(UpdateProcedimentoRequest request, CancellationToken cancellationToken)
    {
        var acesso = ContentAccess.From(_currentUser);

        var procedimento = await _procedimentoRepository.GetByIdForUpdateAsync(request.Id, acesso, cancellationToken);

        if (procedimento is null)
        {
            throw new KeyNotFoundException("Procedimento não encontrado.");
        }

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

            await _unitOfWork.SaveChangesAsync();

            return procedimento.Id;
        }

        if (request.Status == StatusProcedimento.Publicado)
        {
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

            await _unitOfWork.SaveChangesAsync();

            return procedimento.Id;
        }

        throw new ArgumentException("Status do procedimento inválido.");
    }
}