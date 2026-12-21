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

    private readonly IProcedimentoRascunhoRepository _rascunhos;

    private readonly ICurrentUser
        _currentUser;


    public GetProcedimentoByIdHandler(
        IProcedimentoRepository procedimentoRepository,
        ICurrentUser currentUser, IProcedimentoRascunhoRepository rascunhos)
    {
        _procedimentoRepository =
            procedimentoRepository;

        _currentUser =
            currentUser;
        _rascunhos = rascunhos;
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
            (!acesso.PodeEditarProcedimento(procedimento) ||
             !_currentUser.HasPermission(Permissions.Procedimentos.ListarRascunhos))
        )
        {
            throw new UnauthorizedAccessException(
                "Você não possui permissão para visualizar este procedimento."
            );
        }


        var podeEditar = acesso.PodeEditarProcedimento(procedimento) &&
            _currentUser.HasPermission(Permissions.Procedimentos.ConsultarEdicao) &&
            _currentUser.HasPermission(Permissions.Procedimentos.Atualizar);
        var podeExcluir = acesso.PodeEditarConteudo(procedimento) &&
            _currentUser.HasPermission(Permissions.Procedimentos.Excluir);
        if ((podeEditar || podeExcluir) && await _rascunhos.GetByProcedimentoIdAsync(request.Id, cancellationToken) is not null &&
            await _rascunhos.GetByProcedimentoIdByUserAsync(request.Id, acesso, cancellationToken) is null)
        {
            podeEditar = false;
            podeExcluir = false;
        }

        return new GetProcedimentoByIdResult
        {
            PodeEditar = podeEditar,
            PodeExcluir = podeExcluir,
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