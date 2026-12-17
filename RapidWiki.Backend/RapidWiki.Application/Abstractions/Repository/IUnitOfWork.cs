
using System.Data;

namespace RapidWiki.Application.Interfaces;

public interface IUnitOfWork
{
    Task BeginTransactionAsync(IsolationLevel isolationLevel = IsolationLevel.Unspecified);
    Task CommitAsync();
    Task SaveChangesAsync();
    Task RollbackAsync();
}
