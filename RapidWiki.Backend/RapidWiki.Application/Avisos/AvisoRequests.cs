using MediatR;
using RapidWiki.Application.Common.Authorization;
using RapidWiki.Application.Interfaces;
using RapidWiki.Domain.Entities;

namespace RapidWiki.Application.Avisos;

public sealed record ListarAvisos(ConsultaAvisos Consulta) : IRequest<PaginaAvisos>;
public sealed record ObterAviso(Guid Id) : IRequest<AvisoDetalhe?>;
public sealed record ObterOpcoesAviso : IRequest<OpcoesAviso>;
public sealed record SalvarAviso(Guid? Id, AvisoInput Input) : IRequest<Guid?>;
public sealed record PublicarAviso(Guid Id) : IRequest<bool>;
public sealed record FixarAviso(Guid Id, bool Fixado) : IRequest<bool>;
public sealed record ExcluirAviso(Guid Id) : IRequest<bool>;

public sealed class AvisoHandlers(IAvisoRepository repository, ICurrentUser usuario, TimeProvider clock) :
    IRequestHandler<ListarAvisos, PaginaAvisos>, IRequestHandler<ObterAviso, AvisoDetalhe?>,
    IRequestHandler<ObterOpcoesAviso, OpcoesAviso>, IRequestHandler<SalvarAviso, Guid?>,
    IRequestHandler<PublicarAviso, bool>, IRequestHandler<FixarAviso, bool>, IRequestHandler<ExcluirAviso, bool>
{
    private ContentAccess Acesso => ContentAccess.From(usuario);
    private bool PodeCompor => usuario.HasPermission(Permissions.Comunicacao.CriarAviso) ||
        usuario.HasPermission(Permissions.Comunicacao.AtualizarAviso);
    private bool PodeGerenciar => PodeCompor || usuario.HasPermission(Permissions.Comunicacao.PublicarAviso);

    public Task<PaginaAvisos> Handle(ListarAvisos request, CancellationToken ct) =>
        repository.ListarAsync(Acesso, request.Consulta, PodeGerenciar, ct);

    public async Task<AvisoDetalhe?> Handle(ObterAviso request, CancellationToken ct)
    {
        var aviso = await repository.ObterAsync(Acesso, request.Id, PodeGerenciar, ct, PermissoesCiencia.PodeAuditar(usuario));
        return aviso is not null && !usuario.HasPermission(Permissions.Comunicacao.AtualizarAviso)
            ? aviso with { Edicao = null } : aviso;
    }

    public Task<OpcoesAviso> Handle(ObterOpcoesAviso request, CancellationToken ct)
    {
        ExigirEditor();
        if (!PodeCompor)
            throw new UnauthorizedAccessException("Você não pode compor avisos.");
        return repository.OpcoesAsync(ct);
    }

    public Task<Guid?> Handle(SalvarAviso request, CancellationToken ct)
    {
        var acesso = ExigirEditor();
        var input = request.Input;
        if (input.Publico is null || input.Publico.Departamentos is null || input.Publico.Cargos is null ||
            input.Publico.Incluidos is null || input.Publico.Excluidos is null ||
            string.IsNullOrWhiteSpace(input.Titulo) || input.Titulo.Trim().Length > 200 ||
            string.IsNullOrWhiteSpace(input.Conteudo) || input.Conteudo.Length > 20000 ||
            input.CategoriaId == Guid.Empty || !Enum.IsDefined(input.Prioridade) || input.Versao <= 0 ||
            input.RecursoTipo.HasValue != input.RecursoId.HasValue || input.RecursoId == Guid.Empty ||
            input.RecursoTipo is not (null or RecursoAviso.Procedimento or RecursoAviso.Gmud))
            throw new AvisoInvalidoException("Confira o título, o conteúdo, a categoria, a prioridade, o público e o recurso relacionado.");

        if (input.Publico.Geral && !acesso.Global)
            throw new UnauthorizedAccessException("Apenas administradores podem criar avisos gerais.");

        if (input.AgendadoPara.HasValue && !usuario.HasPermission(Permissions.Comunicacao.AgendarAviso))
            throw new UnauthorizedAccessException("Você não pode agendar avisos.");

        if (input.AgendadoPara <= clock.GetUtcNow())
            throw new AvisoInvalidoException("Informe uma data futura para o agendamento.");

        return repository.SalvarAsync(acesso, request.Id, input with { Titulo = input.Titulo.Trim() }, ct);
    }

    public Task<bool> Handle(PublicarAviso request, CancellationToken ct) =>
        repository.PublicarAsync(ExigirEditor(), request.Id, ct);

    public Task<bool> Handle(FixarAviso request, CancellationToken ct) =>
        repository.FixarAsync(ExigirEditor(), request.Id, request.Fixado, ct);

    public Task<bool> Handle(ExcluirAviso request, CancellationToken ct) =>
        repository.ExcluirAsync(ExigirEditor(), request.Id, ct);

    private ContentAccess ExigirEditor() => Acesso is { PodeEditar: true } acesso
        ? acesso : throw new UnauthorizedAccessException("Você não pode gerenciar avisos.");
}
