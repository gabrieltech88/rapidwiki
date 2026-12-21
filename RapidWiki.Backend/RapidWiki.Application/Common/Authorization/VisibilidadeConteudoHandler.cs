using RapidWiki.Application.Atividades;
using RapidWiki.Domain.Enums;
using MediatR;
using RapidWiki.Application.Interfaces;
using RapidWiki.Domain.Entities;

namespace RapidWiki.Application.Common.Authorization;

public sealed record ConsultarVisibilidadeConteudo(string Tipo, Guid Id, int? NovoNivel = null)
    : IRequest<VisibilidadeConteudo>;

public sealed record VisibilidadeConteudo(int NivelMinimo, int NivelMaximo, bool PodeAlterar);

public sealed class VisibilidadeConteudoHandler(ICurrentUser usuario, IProcedimentoRepository procedimentos,
    IProcedimentoRascunhoRepository revisoes, IMapaMentalRepository mapas, IArquivoRepository arquivos,
    IUnitOfWork unitOfWork, IAtividadesConteudo atividades) : IRequestHandler<ConsultarVisibilidadeConteudo, VisibilidadeConteudo>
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
        if (conteudo is null || !(conteudo is Procedimento procedimento
            ? acesso.PodeEditarProcedimento(procedimento)
            : acesso.PodeEditarConteudo(conteudo)))
            throw new KeyNotFoundException("Conteúdo não encontrado.");

        if (request.NovoNivel is { } nivel)
        {
            var anterior = conteudo.NivelMinimo;
            var restritoPor = conteudo.RestritoPorId;
            acesso.AlterarVisibilidade(conteudo, nivel);
            if (anterior != nivel && Contexto(conteudo) is { } contexto)
            {
                if (anterior > nivel)
                    contexto = contexto with { NivelMinimo = anterior, RestritoPorId = restritoPor };
                await atividades.RegistrarAsync(contexto, acesso.Id, AcaoAtividade.AlteracaoVisibilidade, ct,
                    new(NivelAnterior: anterior, NivelNovo: nivel));
            }
            await unitOfWork.SaveChangesAsync();
        }

        return new(conteudo.NivelMinimo, acesso.Nivel, acesso.PodeAlterarVisibilidade(conteudo));
    }

    private static ContextoAtividade? Contexto(IConteudoDepartamental conteudo) => conteudo switch
    {
        Procedimento p when p.Status == StatusProcedimento.Publicado =>
            ContextoAtividade.De(p, p.Rascunho) with { Departamentos = p.Departamentos },
        Procedimento p => ContextoAtividade.De(p),
        MapaMental m when m.VersaoPublicada > 0 => ContextoAtividade.De(m, m.Rascunho) with { Departamentos = m.Departamentos },
        MapaMental m => ContextoAtividade.De(m, m.Rascunho),
        _ => null
    };

    private async Task<Procedimento?> ObterProcedimentoAsync(Guid id, ContentAccess acesso, CancellationToken ct)
    {
        var procedimento = await procedimentos.GetByIdForUpdateAsync(id, acesso, ct);
        if (procedimento?.Rascunho is not null &&
            await revisoes.GetByProcedimentoIdByUserAsync(id, acesso, ct) is null)
            return null;
        return procedimento;
    }
}
