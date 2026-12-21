using MediatR;
using RapidWiki.Application.Common;
using RapidWiki.Application.Common.Authorization;
using RapidWiki.Application.Common.Dto;
using RapidWiki.Application.GetProcedimentoById;
using RapidWiki.Application.Interfaces;
using RapidWiki.Domain.Entities;
using RapidWiki.Domain.Enums;

namespace RapidWiki.Application.GetProcedimentoForEdit;

public class GetProcedimentoForEditHandler(IProcedimentoRepository procedimentos,
    IProcedimentoRascunhoRepository rascunhos, ICurrentUser usuario)
    : IRequestHandler<GetProcedimentoForEditRequest, GetProcedimentoByIdResult>
{
    public async Task<GetProcedimentoByIdResult> Handle(GetProcedimentoForEditRequest request, CancellationToken ct)
    {
        var acesso = ContentAccess.From(usuario);
        var procedimento = await procedimentos.GetByIdByUserAsync(request.Id, acesso, ct);
        if (procedimento is not null && acesso.PodeEditarProcedimento(procedimento) &&
            (procedimento.Status != StatusProcedimento.Publicado || usuario.HasPermission(Permissions.Procedimentos.Consultar)))
        {
            if (procedimento.Status == StatusProcedimento.Rascunho ||
                await rascunhos.GetByProcedimentoIdAsync(request.Id, ct) is null)
                return Projetar(procedimento, podeAlterarDepartamentos: acesso.PodeEditarConteudo(procedimento));

            var editavel = await rascunhos.GetByProcedimentoIdByUserAsync(request.Id, acesso, ct);
            if (editavel is not null)
                return Projetar(procedimento, editavel, podeAlterarDepartamentos: acesso.PodeEditarConteudo(procedimento));
        }

        if (usuario.HasPermission(Permissions.Procedimentos.Aprovar) &&
            await rascunhos.ObterParaAprovacaoAsync(request.Id, acesso, ct) is { } revisao)
            return Projetar(revisao.Procedimento, revisao, somenteAprovacao: true);

        throw new KeyNotFoundException("Procedimento ou revisão indisponível.");
    }

    private static GetProcedimentoByIdResult Projetar(Procedimento procedimento,
        ProcedimentoRascunho? revisao = null, bool somenteAprovacao = false, bool podeAlterarDepartamentos = false) => new()
    {
        Id = procedimento.Id,
        Versao = procedimento.Versao,
        SomenteAprovacao = somenteAprovacao,
        PossuiVersaoPublicada = procedimento.Status == StatusProcedimento.Publicado,
        PodeAlterarDepartamentos = podeAlterarDepartamentos,
        Titulo = revisao?.Titulo ?? procedimento.Titulo,
        Descricao = revisao?.Descricao ?? procedimento.Descricao,
        Conteudo = revisao?.Conteudo ?? procedimento.Conteudo,
        Autor = new AutorDto { Id = procedimento.Autor.Id, Nome = procedimento.Autor.Nome },
        Departamentos = (revisao?.Departamentos ?? procedimento.Departamentos)
            .Select(d => new DepartamentoDto { Id = d.Id, Nome = d.Nome }).ToArray(),
        Status = revisao is null ? procedimento.Status : StatusProcedimento.Rascunho,
        CriadoEm = somenteAprovacao ? revisao!.CriadoEm : procedimento.CriadoEm,
        AtualizadoEm = revisao?.AtualizadoEm ?? procedimento.AtualizadoEm
    };
}
