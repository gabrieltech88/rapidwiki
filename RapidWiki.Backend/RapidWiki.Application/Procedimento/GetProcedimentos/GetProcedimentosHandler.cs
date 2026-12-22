using RapidWiki.Application.Common.Authorization;
using MediatR;
using RapidWiki.Application.GetProcedimentosRequest;
using RapidWiki.Application.Interfaces;
using RapidWiki.Domain.Entities;
using RapidWiki.Domain.Enums;

public class GetProcedimentosHandler : IRequestHandler<GetProcedimentosRequest, GetProcedimentosResult>
{
    private readonly ICurrentUser _currentUser;
    private readonly IProcedimentoRepository _procedimentoRepository;

    public GetProcedimentosHandler(ICurrentUser currentUser, IProcedimentoRepository procedimentoRepository)
    {
        _currentUser = currentUser;
        _procedimentoRepository = procedimentoRepository;
    }

    public async Task<GetProcedimentosResult> Handle(GetProcedimentosRequest request, CancellationToken cancellationToken)
    {
        var acesso = ContentAccess.From(_currentUser);
        var canViewDrafts = acesso.PodeEditar && _currentUser.HasPermission(Permissions.Procedimentos.ListarRascunhos);

        StatusProcedimento? status = request.Status;

        if (!canViewDrafts)
        {
            if (status == StatusProcedimento.Rascunho)
            {
                throw new UnauthorizedAccessException(
                    "Você não tem permissão para visualizar rascunhos."
                );
            }

            status = StatusProcedimento.Publicado;
        }

        return await _procedimentoRepository
            .GetPagedByUserAsync(
                acesso,
                request.Page,
                request.Search,
                request.DepartamentoId,
                status,
                cancellationToken
            );
    }
}