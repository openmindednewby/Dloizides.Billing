using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Npgsql;

namespace Billing.EntityFrameworkCore;

internal static class AccountTransaction
{
    private const string OperationIdIndexSuffix = "OperationId";

    public static async Task<T> RunAsync<T>(InvoicingStore store, Guid accountId, Func<CancellationToken, Task<T>> write, Func<CancellationToken, Task<ExecutionResult<T>>> stored, T conflict, CancellationToken cancellationToken)
    {
        try
        {
            return await ExecuteAsync(store, accountId, write, stored, cancellationToken);
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: { } name }
            && name.EndsWith(OperationIdIndexSuffix, StringComparison.Ordinal))
        {
            return conflict;
        }
    }

    private static Task<T> ExecuteAsync<T>(InvoicingStore store, Guid accountId, Func<CancellationToken, Task<T>> write, Func<CancellationToken, Task<ExecutionResult<T>>> stored, CancellationToken cancellationToken) =>
        store.ExecutionStrategy().ExecuteAsync(
            accountId,
            async (_, account, token) =>
            {
                store.ForgetTracked();
                await using var transaction = await store.BeginTransactionAsync(token);
                await store.LockAccountAsync(account, token);
                var earlier = await stored(token);
                var result = earlier.IsSuccessful ? earlier.Result : await write(token);
                await transaction.CommitAsync(token);
                return result;
            },
            async (_, _, token) =>
            {
                store.ForgetTracked();
                return await stored(token);
            },
            cancellationToken);
}
