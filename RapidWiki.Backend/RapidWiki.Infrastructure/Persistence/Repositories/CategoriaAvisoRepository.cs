using RapidWiki.Infrastructure.Avisos;
using Microsoft.EntityFrameworkCore;
using MySqlConnector;
using RapidWiki.Application.Exceptions;
using RapidWiki.Application.Interfaces;
using RapidWiki.Domain.Entities;

namespace RapidWiki.Infrastructure.Persistence.Repositories;

public sealed class CategoriaAvisoRepository(RapidWikiDbContext db, IUnitOfWork unitOfWork)
    : ICategoriaAvisoRepository
{
    public async Task<IReadOnlyList<CategoriaAviso>> ListarAsync(CancellationToken ct) =>
        await db.CategoriasAvisos.AsNoTracking().Where(categoria => categoria.Id != AvisoAutomatico.CategoriaId)
            .OrderBy(categoria => categoria.Nome).ToListAsync(ct);

    public Task<CategoriaAviso?> ObterAsync(Guid id, CancellationToken ct) =>
        db.CategoriasAvisos.SingleOrDefaultAsync(categoria => categoria.Id == id && categoria.Id != AvisoAutomatico.CategoriaId, ct);

    public void Adicionar(CategoriaAviso categoria) => db.CategoriasAvisos.Add(categoria);
    public void Remover(CategoriaAviso categoria) => db.CategoriasAvisos.Remove(categoria);

    public async Task SalvarAsync()
    {
        try
        {
            await unitOfWork.SaveChangesAsync();
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new ConflictException("A categoria foi alterada. Atualize a lista e tente novamente.");
        }
        catch (DbUpdateException error) when (error.InnerException is MySqlException
            { ErrorCode: MySqlErrorCode.DuplicateKeyEntry })
        {
            throw new ConflictException("Já existe uma categoria de avisos com esse nome.");
        }
        catch (DbUpdateException error) when (error.InnerException is MySqlException
            { ErrorCode: MySqlErrorCode.RowIsReferenced2 })
        {
            throw new ConflictException("A categoria está em uso. Desative-a para preservar os avisos.");
        }
    }
}
