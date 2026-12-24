using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Billing.EntityFrameworkCore.Tests.Infrastructure;

public sealed class RetryAfterCommitStrategy : IExecutionStrategy
{
    private readonly DbContext _context;

    public RetryAfterCommitStrategy(ExecutionStrategyDependencies dependencies)
    {
        _context = dependencies.CurrentContext.Context;
    }

    public bool RetriesOnFailure => true;

    public TResult Execute<TState, TResult>(TState state, Func<DbContext, TState, TResult> operation, Func<DbContext, TState, ExecutionResult<TResult>>? verifySucceeded) =>
        throw new NotSupportedException("Only the async path is simulated.");

    public async Task<TResult> ExecuteAsync<TState, TResult>(TState state, Func<DbContext, TState, CancellationToken, Task<TResult>> operation, Func<DbContext, TState, CancellationToken, Task<ExecutionResult<TResult>>>? verifySucceeded, CancellationToken cancellationToken = default)
    {
        await operation(_context, state, cancellationToken);
        if (verifySucceeded is not null)
        {
            var verified = await verifySucceeded(_context, state, cancellationToken);
            if (verified.IsSuccessful)
            {
                return verified.Result;
            }
        }

        return await operation(_context, state, cancellationToken);
    }
}
