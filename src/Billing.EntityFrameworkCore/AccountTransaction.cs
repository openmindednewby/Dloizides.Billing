using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Billing.EntityFrameworkCore;

internal static class AccountTransaction
{
    public static Task<T> RunAsync<T>(InvoicingStore store, Guid accountId, Func<CancellationToken, Task<T>> work, Func<CancellationToken, Task<ExecutionResult<T>>> stored, CancellationToken cancellationToken) =>
        store.ExecutionStrategy().ExecuteAsync(
            accountId,
            async (_, account, token) =>
            {
                store.ForgetTracked();
                await using var transaction = await store.BeginTransactionAsync(token);
                await store.LockAccountAsync(account, token);
                var earlier = await stored(token);
                var result = earlier.IsSuccessful ? earlier.Result : await work(token);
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
