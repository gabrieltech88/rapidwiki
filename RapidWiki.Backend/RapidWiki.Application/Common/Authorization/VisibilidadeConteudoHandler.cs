using MediatR;
using RapidWiki.Application.Interfaces;
using RapidWiki.Domain.Entities;

namespace RapidWiki.Application.Common.Authorization;

public sealed record ConsultarVisibilidadeConteudo(string Tipo, Guid Id, int? NovoNivel = null)
    : IRequest<VisibilidadeConteudo>;

public sealed record VisibilidadeConteudo(int NivelMinimo, int NivelMaximo, bool PodeAlterar);

public sealed class VisibilidadeConteudoHandler(ICurrentUser usuario, IProcedimentoRepository procedimentos,
    IProcedimentoRascunhoRepository revisoes, IMapaMentalRepository mapas, IArquivoRepository arquivos,
    IUnitOfWork unitOfWork) : IRequestHandler<ConsultarVisibilidadeConteudo, VisibilidadeConteudo>
{
    public async Task<VisibilidadeConteudo> Handle(ConsultarVisibilidadeConteudo request, CancellationToken ct)
    {
        var acesso = ContentAccess.From(usuario);
        if (!acesso.PodeEditar)
            throw new UnauthorizedAccessException("Você não possui permissão para gerenciar visibilidade.");

        IConteudoDepartamental? conteudo = request.Tipo switch
        {
            "procedimentos" => await ObterProcedimentoAsync(request.Id, acesso, ct),
            "mapas-mentais" => await mapas.ConsultarParaEdicaoAsync(request.Id, acesso, rastrear: true, ct),
            "arquivos" => await arquivos.GetAccessibleByIdAsync(request.Id, acesso, ct),
            _ => null
        };
        if (conteudo is null || !acesso.PodeEditarConteudo(conteudo))
            throw new KeyNotFoundException("Conteúdo não encontrado.");

        if (request.NovoNivel is { } nivel)
        {
            acesso.AlterarVisibilidade(conteudo, nivel);
            await unitOfWork.SaveChangesAsync();
        }

        return new(conteudo.NivelMinimo, acesso.Nivel, acesso.PodeAlterarVisibilidade(conteudo));
    }

    private async Task<Procedimento?> ObterProcedimentoAsync(Guid id, ContentAccess acesso, CancellationToken ct)
    {
        var procedimento = await procedimentos.GetByIdForUpdateAsync(id, acesso, ct);
        if (procedimento?.Rascunho is not null &&
            await revisoes.GetByProcedimentoIdByUserAsync(id, acesso, ct) is null)
            return null;
        return procedimento;
    }
}
