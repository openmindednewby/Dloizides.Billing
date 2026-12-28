using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;

namespace Billing.EntityFrameworkCore;

internal static class AccountContext
{
    public static async Task<BillingDbContext> CreateAsync(BillingDbContext caller, CancellationToken cancellationToken)
    {
        var options = (DbContextOptions<BillingDbContext>)caller.GetService<IDbContextOptions>();
        var context = new BillingDbContext(options);
        context.Database.SetDbConnection(caller.Database.GetDbConnection());
        if (caller.Database.CurrentTransaction is { } transaction)
        {
            await context.Database.UseTransactionAsync(transaction.GetDbTransaction(), cancellationToken);
        }

        return context;
    }
}
