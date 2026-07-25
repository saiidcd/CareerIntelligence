using CareerIntelligence.Application.Abstractions;
using Microsoft.EntityFrameworkCore.Storage;

namespace CareerIntelligence.Infrastructure.Persistence;

public sealed class EfApplicationTransaction(IDbContextTransaction transaction) : IApplicationTransaction
{
    public Task CommitAsync(CancellationToken cancellationToken)
        => transaction.CommitAsync(cancellationToken);

    public ValueTask DisposeAsync()
        => transaction.DisposeAsync();
}
