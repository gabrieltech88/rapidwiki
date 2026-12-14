using MediatR;
using RapidWiki.Application.Interfaces;
using RapidWiki.Domain.Entities;

namespace RapidWiki.Application.CreateUsuario;

public class CreateUsuarioHandler : IRequestHandler<CreateUsuarioRequest, CreateUsuarioResult>
{
    private readonly IUsuarioRepository _usuarioRepository;
    private readonly IDepartamentoRepository _departamentoRepository;
    private readonly IIdentityService _identityService;
    private readonly IUnitOfWork _unitOfWork;

    public CreateUsuarioHandler(
        IUsuarioRepository usuarioRepository,
        IDepartamentoRepository departamentoRepository,
        IIdentityService identityService,
        IUnitOfWork unitOfWork)
    {
        _usuarioRepository = usuarioRepository;
        _departamentoRepository = departamentoRepository;
        _identityService = identityService;
        _unitOfWork = unitOfWork;
    }

    public async Task<CreateUsuarioResult> Handle(CreateUsuarioRequest request, CancellationToken cancellationToken)
    {
        await _unitOfWork.BeginTransactionAsync();

        try
        {
            var usuario = new Usuario(
                Guid.NewGuid(),
                request.Nome
            );

            usuario.DefinirGerente(request.Gerente);

            foreach (var departamentoId in request.DepartamentoIds)
            {
                var departamento = await _departamentoRepository.GetByIdAsync(departamentoId);

                if (departamento is null)
                {
                    throw new CreateUsuarioValidationException(
                        "departamentoIds", ["Um dos departamentos selecionados não está mais disponível. Revise a seleção."]);
                }

                usuario.Departamentos.Add(departamento);
            }

            await _usuarioRepository.CreateAsync(usuario);

            await _identityService.CreateUsuarioAsync(
                usuario.Id,
                request.Email,
                request.Password,
                request.Role,
                request.Telefone
            );

            await _unitOfWork.SaveChangesAsync();
            await _unitOfWork.CommitAsync();

            return new CreateUsuarioResult
            {
                Id = usuario.Id
            };
        }
        catch
        {
            await _unitOfWork.RollbackAsync();
            throw;
        }
    }
}
