using RapidWiki.Application.Common.Authorization;
using MediatR;
using RapidWiki.Application.Interfaces;

namespace RapidWiki.Application.GetRascunhos;

public class GetRascunhosHandler : IRequestHandler<GetRascunhosRequest, GetRascunhosResult>
{
    private readonly ICurrentUser _currentUser;
    private readonly IProcedimentoRascunhoRepository _procedimentoRascunhoRepository;

    public GetRascunhosHandler(ICurrentUser currentUser, IProcedimentoRascunhoRepository procedimentoRascunhoRepository)
    {
        _currentUser = currentUser;
        _procedimentoRascunhoRepository = procedimentoRascunhoRepository;
    }

    public async Task<GetRascunhosResult> Handle(GetRascunhosRequest request, CancellationToken cancellationToken)
    {
        var acesso = ContentAccess.From(_currentUser);
        if (!acesso.PodeEditar)
        {
            throw new UnauthorizedAccessException("Você não possui permissão para visualizar rascunhos.");
        }

        return await _procedimentoRascunhoRepository.GetPagedAsync(acesso, request.Page, request.Search, cancellationToken);
    }
}