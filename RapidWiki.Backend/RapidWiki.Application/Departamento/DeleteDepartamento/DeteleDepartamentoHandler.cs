using MediatR;
using RapidWiki.Application.Exceptions;
using RapidWiki.Application.Interfaces;

namespace RapidWiki.Application.DeleteDepartamento;

public class DeleteDepartamentoHandler : IRequestHandler<DeleteDepartamentoRequest, Guid>
{
    private readonly IDepartamentoRepository _departamentoRepository;
    private readonly IGmudRepository _gmudRepository;

    public DeleteDepartamentoHandler(IDepartamentoRepository departamentoRepository, IGmudRepository gmudRepository)
    {
        _departamentoRepository = departamentoRepository;
        _gmudRepository = gmudRepository;
    }

    public async Task<Guid> Handle(DeleteDepartamentoRequest request, CancellationToken cancellationToken)
    {
        var departamento = await _departamentoRepository.GetByIdAsync(request.Id);

        if (departamento is null)
            throw new KeyNotFoundException("Departamento não encontrado.");

        if (await _gmudRepository.ExisteComDepartamentoAsync(request.Id, cancellationToken))
            throw new ConflictException("O departamento aparece em GMUDs (setor impactado ou ocorrência) e não pode ser excluído.");

        await _departamentoRepository.DeleteAsync(request.Id);

        return request.Id;
    }
}
