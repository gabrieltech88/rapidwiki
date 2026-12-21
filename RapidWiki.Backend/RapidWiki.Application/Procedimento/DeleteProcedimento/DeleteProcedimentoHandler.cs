using RapidWiki.Application.Common.Authorization;
using MediatR;
using RapidWiki.Application.Interfaces;

namespace RapidWiki.Application.DeleteProcedimento;

public class DeleteProcedimentoHandler : IRequestHandler<DeleteProcedimentoRequest, Guid>
{
    private readonly ICurrentUser _currentUser;
    private readonly IProcedimentoRepository _procedimentoRepository;
    private readonly IProcedimentoRascunhoRepository _procedimentoRascunhoRepository;
    private readonly IUnitOfWork _unitOfWork;

    public DeleteProcedimentoHandler(ICurrentUser currentUser, IProcedimentoRepository procedimentoRepository, IProcedimentoRascunhoRepository procedimentoRascunhoRepository, IUnitOfWork unitOfWork)
    {
        _currentUser = currentUser;
        _procedimentoRepository = procedimentoRepository;
        _procedimentoRascunhoRepository = procedimentoRascunhoRepository;
        _unitOfWork = unitOfWork;
    }

    public async Task<Guid> Handle(DeleteProcedimentoRequest request, CancellationToken cancellationToken)
    {
        var acesso = ContentAccess.From(_currentUser);

        if (!acesso.PodeEditar)
        {
            throw new UnauthorizedAccessException("Você não possui permissão para excluir procedimentos.");
        }

        var procedimento = await _procedimentoRepository.GetByIdForUpdateAsync(request.Id, acesso, cancellationToken);

        if (procedimento is null || !acesso.PodeEditarConteudo(procedimento))
        {
            throw new KeyNotFoundException("Procedimento não encontrado.");
        }

        var rascunho = await _procedimentoRascunhoRepository.GetByProcedimentoIdAsync(request.Id, cancellationToken);

        if (rascunho is not null)
        {
            if (await _procedimentoRascunhoRepository.GetByProcedimentoIdByUserAsync(request.Id, acesso, cancellationToken) is null)
                throw new KeyNotFoundException("Procedimento não encontrado.");
            _procedimentoRascunhoRepository.Delete(rascunho);
        }

        await _procedimentoRepository.DeleteAsync(request.Id);
        await _unitOfWork.SaveChangesAsync();

        return request.Id;
    }
}
