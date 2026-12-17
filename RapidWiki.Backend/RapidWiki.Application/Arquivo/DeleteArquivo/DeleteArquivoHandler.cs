using RapidWiki.Application.Common.Authorization;
using MediatR;
using RapidWiki.Application.Interfaces;

namespace RapidWiki.Application.DeleteArquivo;

public class DeleteArquivoHandler
    : IRequestHandler<DeleteArquivoRequest, bool>
{
    private readonly ICurrentUser _currentUser;
    private readonly IArquivoRepository _arquivoRepository;
    private readonly IArquivoStorageService _arquivoStorageService;
    private readonly IUnitOfWork _unitOfWork;

    public DeleteArquivoHandler(
        ICurrentUser currentUser,
        IArquivoRepository arquivoRepository,
        IArquivoStorageService arquivoStorageService,
        IUnitOfWork unitOfWork)
    {
        _currentUser = currentUser;
        _arquivoRepository = arquivoRepository;
        _arquivoStorageService = arquivoStorageService;
        _unitOfWork = unitOfWork;
    }

    public async Task<bool> Handle(
        DeleteArquivoRequest request,
        CancellationToken cancellationToken)
    {
        var acesso = ContentAccess.From(_currentUser);
        var arquivo =
            await _arquivoRepository.GetAccessibleByIdAsync(request.ArquivoId, acesso, cancellationToken);

        if (arquivo is null || !acesso.PodeEditarConteudo(arquivo))
            return false;

        await _arquivoRepository.DeleteAsync(
            arquivo.Id
        );

        await _unitOfWork.SaveChangesAsync();
        await _arquivoStorageService.ExcluirAsync(arquivo.Id, arquivo.Nome);

        return true;
    }
}