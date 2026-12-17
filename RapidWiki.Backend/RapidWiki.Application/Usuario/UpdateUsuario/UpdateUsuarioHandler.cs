using System.Data;
using MediatR;
using RapidWiki.Application.Interfaces;
using RapidWiki.Domain.Entities;

namespace RapidWiki.Application.UpdateUsuario;

public class UpdateUsuarioHandler(
    IDepartamentoRepository departamentoRepository,
    IUnitOfWork unitOfWork,
    IUsuarioRepository usuarioRepository,
    IIdentityService identityService) : IRequestHandler<UpdateUsuarioRequest, Guid>
{
    public async Task<Guid> Handle(UpdateUsuarioRequest request, CancellationToken cancellationToken)
    {
        if (request.DepartamentosIds.Count == 0)
            throw new ArgumentException("O usuário deve possuir pelo menos um departamento");

        await unitOfWork.BeginTransactionAsync(IsolationLevel.ReadCommitted);
        try
        {
            var usuario = await usuarioRepository.GetForUpdateAsync(request.Id, cancellationToken);
            if (usuario is null)
                throw new KeyNotFoundException("Usuário não encontrado");

            var departamentos = new List<Departamento>();
            foreach (var departamentoId in request.DepartamentosIds.Distinct())
            {
                var departamento = await departamentoRepository.GetByIdAsync(departamentoId);
                if (departamento is null)
                    throw new KeyNotFoundException($"Departamento com ID {departamentoId} não encontrado.");

                departamentos.Add(departamento);
            }

            usuario.Atualizar(request.Nome, departamentos);
            if (request.Gerente is { } gerente)
                usuario.DefinirGerente(gerente);

            await identityService.UpdateUsuarioAsync(request.Id, request.Email, request.Role, request.Telefone);
            await unitOfWork.SaveChangesAsync();
            await unitOfWork.CommitAsync();
            return usuario.Id;
        }
        catch
        {
            await unitOfWork.RollbackAsync();
            throw;
        }
    }
}
