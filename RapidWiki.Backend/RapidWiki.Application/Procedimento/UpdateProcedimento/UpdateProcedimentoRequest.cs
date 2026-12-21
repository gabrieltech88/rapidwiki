using MediatR;
using System.ComponentModel.DataAnnotations;
using RapidWiki.Domain.Enums;

namespace RapidWiki.Application.UpdateProcedimento;

public record UpdateProcedimentoRequest(
    Guid Id,
    string Titulo,
    string Descricao,
    List<Guid> DepartamentosIds,
    string Conteudo,
    StatusProcedimento Status,
    [Required, Range(0, long.MaxValue)] long? Versao
) : IRequest<Guid>;

