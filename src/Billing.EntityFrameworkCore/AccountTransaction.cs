using Microsoft.EntityFrameworkCore;

namespace Billing.EntityFrameworkCore;

internal static class AccountTransaction
{
    public static Task<T> RunAsync<T>(InvoicingStore store, Guid accountId, Func<CancellationToken, Task<T>> work, CancellationToken cancellationToken) =>
        store.ExecutionStrategy().ExecuteAsync(
            async token =>
            {
                store.ForgetTracked();
                await using var transaction = await store.BeginTransactionAsync(token);
                await store.LockAccountAsync(accountId, token);
                var result = await work(token);
                await transaction.CommitAsync(token);
                return result;
            },
            cancellationToken);
}
