using RapidWiki.Application.Common.Authorization;
using MediatR;
using RapidWiki.Application.Common;
using RapidWiki.Application.Common.Dto;
using RapidWiki.Application.Interfaces;
using RapidWiki.Domain.Enums;

namespace RapidWiki.Application.GetProcedimentoById;

public class GetProcedimentoByIdHandler
    : IRequestHandler<
        GetProcedimentoByIdRequest,
        GetProcedimentoByIdResult>
{
    private readonly IProcedimentoRepository
        _procedimentoRepository;

    private readonly ICurrentUser
        _currentUser;


    public GetProcedimentoByIdHandler(
        IProcedimentoRepository procedimentoRepository,
        ICurrentUser currentUser)
    {
        _procedimentoRepository =
            procedimentoRepository;

        _currentUser =
            currentUser;
    }


    public async Task<GetProcedimentoByIdResult> Handle(
        GetProcedimentoByIdRequest request,
        CancellationToken cancellationToken)
    {
        var acesso = ContentAccess.From(_currentUser);

        var procedimento =
            await _procedimentoRepository
                .GetByIdByUserAsync(
                    request.Id,
                    acesso,
                    cancellationToken
                );


        if (procedimento is null)
        {
            throw new KeyNotFoundException(
                "Procedimento não encontrado."
            );
        }


        /*
         * Um usuário comum não pode acessar
         * diretamente um procedimento que
         * ainda nunca foi publicado.
         */
        if (
            procedimento.Status ==
                StatusProcedimento.Rascunho
            &&
            (!acesso.PodeEditarConteudo(procedimento) ||
             !_currentUser.HasPermission(Permissions.Procedimentos.ListarRascunhos))
        )
        {
            throw new UnauthorizedAccessException(
                "Você não possui permissão para visualizar este procedimento."
            );
        }


        return new GetProcedimentoByIdResult
        {
            Id =
                procedimento.Id,

            Titulo =
                procedimento.Titulo,

            Descricao =
                procedimento.Descricao,

            Autor =
                new AutorDto
                {
                    Id =
                        procedimento.Autor.Id,

                    Nome =
                        procedimento.Autor.Nome
                },

            Departamentos =
                procedimento
                    .Departamentos
                    .Select(
                        departamento =>
                            new DepartamentoDto
                            {
                                Id =
                                    departamento.Id,

                                Nome =
                                    departamento.Nome
                            }
                    )
                    .ToList(),

            Conteudo =
                procedimento.Conteudo,

            Status =
                procedimento.Status,

            CriadoEm =
                procedimento.CriadoEm,

            AtualizadoEm =
                procedimento.AtualizadoEm
        };
    }
}