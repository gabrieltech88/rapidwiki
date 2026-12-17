using Microsoft.EntityFrameworkCore;
using MySqlConnector;
using RapidWiki.Application.Common.Dto;
using RapidWiki.Application.Exceptions;
using RapidWiki.Application.Interfaces;
using RapidWiki.Application.MapasMentais;
using RapidWiki.Domain.Entities;

namespace RapidWiki.Infrastructure.Persistence.Repositories;

public class DepartamentoRepository : IDepartamentoRepository
{
    private readonly RapidWikiDbContext _context;
    private readonly IUnitOfWork _unitOfWork;

    public DepartamentoRepository(RapidWikiDbContext context, IUnitOfWork unitOfWork)
    {
        _context = context;
        _unitOfWork = unitOfWork;

    }

    public async Task<Departamento> CreateAsync(Departamento entity)
    {        
        var result = await _context.Departamentos.AddAsync(entity);
        await _unitOfWork.SaveChangesAsync();

        return result.Entity;
    }


    public async Task DeleteAsync(Guid id)
    {
        await using var transaction = await _context.Database.BeginTransactionAsync();
        var rows = await _context.Departamentos.FromSqlInterpolated(
            $"SELECT * FROM Departamentos WHERE Id = {id} FOR UPDATE").ToListAsync();
        if (rows.SingleOrDefault() is not { } departamento)
            return;

        // Carrega os vínculos para auditar as remoções que o MySQL faria em cascata.
        await _context.Set<Dictionary<string, object>>(RapidWikiDbContext.EntidadeVinculoDepartamento)
            .Where(vinculo => EF.Property<Guid>(vinculo, "DepartamentosId") == id)
            .LoadAsync();
        _context.Departamentos.Remove(departamento);

        try
        {
            await _unitOfWork.SaveChangesAsync();
            await transaction.CommitAsync();
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new ConflictException("O departamento foi alterado. Atualize a página e tente novamente.");
        }
        catch (DbUpdateException erro) when (
            erro.InnerException is MySqlException { ErrorCode: MySqlErrorCode.RowIsReferenced2 })
        {
            if (await _context.MapasMentais.AnyAsync(m => m.Departamentos.Any(d => d.Id == id)) ||
                await _context.MapasMentaisRascunhos.AnyAsync(r => r.Departamentos.Any(d => d.Id == id)))
                throw new MapaMentalException(FalhaMapaMental.Conflito,
                    "Remaneje os mapas mentais que usam este departamento antes de excluí-lo.");

            throw;
        }
    }

    public async Task<IEnumerable<Departamento>> GetAllAsync()
    {
        return await _context.Departamentos.AsNoTracking().ToListAsync();
    }

    public async Task<Departamento?> GetByIdAsync(Guid id)
    {
        return await _context.Departamentos.FindAsync(id);
    }

    public async Task<IEnumerable<Departamento>> GetByUserAsync(Guid usuarioId, bool hasGlobalAccess, CancellationToken cancellationToken = default)
    {
        return await DepartamentosAcessiveis(usuarioId, hasGlobalAccess)
            .OrderBy(departamento => departamento.Nome)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<DepartamentoDto>> GetFavoritosAsync(
        Guid usuarioId, bool hasGlobalAccess, CancellationToken cancellationToken)
    {
        return await DepartamentosAcessiveis(usuarioId, hasGlobalAccess)
            .Where(departamento => _context.DepartamentosFavoritos.Any(
                favorito => favorito.UsuarioId == usuarioId && favorito.DepartamentoId == departamento.Id))
            .OrderBy(departamento => departamento.Nome)
            .Select(departamento => new DepartamentoDto { Id = departamento.Id, Nome = departamento.Nome })
            .ToListAsync(cancellationToken);
    }

    public async Task<bool> AdicionarFavoritoAsync(
        Guid usuarioId, Guid departamentoId, bool hasGlobalAccess, CancellationToken cancellationToken)
    {
        var temAcesso = await DepartamentosAcessiveis(usuarioId, hasGlobalAccess)
            .AnyAsync(departamento => departamento.Id == departamentoId, cancellationToken);

        if (!temAcesso)
            return false;

        var favorito = new DepartamentoFavorito(usuarioId, departamentoId);
        var entry = _context.DepartamentosFavoritos.Add(favorito);

        try
        {
            await _unitOfWork.SaveChangesAsync();
            return true;
        }
        catch (DbUpdateException exception) when (
            exception.InnerException is MySqlException { ErrorCode: MySqlErrorCode.DuplicateKeyEntry })
        {
            // A chave composta também cobre inserções simultâneas.
            entry.State = EntityState.Detached;
            return true;
        }
        catch (DbUpdateException exception) when (
            exception.InnerException is MySqlException { ErrorCode: MySqlErrorCode.NoReferencedRow2 })
        {
            // O usuário ou o departamento pode ter sido excluído depois da consulta.
            entry.State = EntityState.Detached;
            return false;
        }
    }

    public async Task RemoverFavoritoAsync(Guid usuarioId, Guid departamentoId, CancellationToken cancellationToken)
    {
        await _context.DepartamentosFavoritos
            .Where(favorito => favorito.UsuarioId == usuarioId && favorito.DepartamentoId == departamentoId)
            .ExecuteDeleteAsync(cancellationToken);
    }

    private IQueryable<Departamento> DepartamentosAcessiveis(Guid usuarioId, bool hasGlobalAccess)
    {
        var query = _context.Departamentos.AsNoTracking();

        return hasGlobalAccess
            ? query
            : query.Where(departamento => departamento.Usuarios.Any(usuario => usuario.Id == usuarioId));
    }

    public async Task UpdateAsync(Departamento entity)
    {
        _context.Departamentos.Update(entity);
        try
        {
            await _unitOfWork.SaveChangesAsync();
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new ConflictException("O departamento foi alterado. Atualize a página e tente novamente.");
        }
    }
}
