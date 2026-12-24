using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Billing.EntityFrameworkCore.Tests.Infrastructure;

public sealed class ThrowOnDraftReadInterceptor : DbCommandInterceptor
{
    public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default) =>
        command.CommandText.Contains("\"InvoiceDrafts\"", StringComparison.Ordinal)
            ? throw new InvalidOperationException("Forced failure reading the draft.")
            : base.ReaderExecutingAsync(command, eventData, result, cancellationToken);
}
