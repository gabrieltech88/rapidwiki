using MySqlConnector;
using System.Data;
using RapidWiki.Application.Exceptions;
using RapidWiki.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using RapidWiki.Application.Interfaces;

namespace RapidWiki.Infrastructure.Persistence;

public class UnitOfWork : IUnitOfWork
{
    private readonly RapidWikiDbContext _context;

    public UnitOfWork(RapidWikiDbContext context)
    {
        _context = context;
    }

    public async Task BeginTransactionAsync(IsolationLevel isolationLevel = IsolationLevel.Unspecified)
    {
        await _context.Database.BeginTransactionAsync(isolationLevel);
    }

    public async Task CommitAsync()
    {
        await _context.Database.CommitTransactionAsync();
    }

    public async Task RollbackAsync()
    {
        await _context.Database.RollbackTransactionAsync();
    }

    public async Task SaveChangesAsync()
    {
        try
        {
            await _context.SaveChangesAsync();
        }
        catch (DbUpdateException erro) when (erro.InnerException is MySqlException { Number: 1451 or 1452 } mysql &&
            mysql.Message.Contains("FK_VersoesPublicadasArquivos_Arquivos_ArquivoId", StringComparison.Ordinal))
        {
            throw new ConflictException("O vínculo do arquivo com uma versão publicada foi alterado. Recarregue e tente novamente.");
        }
        catch (DbUpdateConcurrencyException erro) when (erro.Entries.All(e =>
            e.Entity is IConteudoDepartamental or ImagemProcedimento))
        {
            throw new ConflictException("O conteúdo foi alterado. Recarregue e tente novamente.");
        }
    }
}
