using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Billing.EntityFrameworkCore.Tests.Infrastructure;

public sealed class FailIssuedInvoiceInsertInterceptor : DbCommandInterceptor
{
    private readonly Guid _accountId;

    public FailIssuedInvoiceInsertInterceptor(Guid accountId)
    {
        _accountId = accountId;
    }

    public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
    {
        ThrowWhenIssuedInvoiceInsertForAccount(command);
        return base.ReaderExecutingAsync(command, eventData, result, cancellationToken);
    }

    public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(DbCommand command, CommandEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        ThrowWhenIssuedInvoiceInsertForAccount(command);
        return base.NonQueryExecutingAsync(command, eventData, result, cancellationToken);
    }

    private void ThrowWhenIssuedInvoiceInsertForAccount(DbCommand command)
    {
        var insertsIssuedInvoice = command.CommandText.Contains("INSERT", StringComparison.OrdinalIgnoreCase)
            && command.CommandText.Contains("\"IssuedInvoices\"", StringComparison.Ordinal);
        var forAccount = command.Parameters.Cast<DbParameter>().Any(parameter => parameter.Value is Guid id && id == _accountId);
        if (insertsIssuedInvoice && forAccount)
        {
            throw new InvalidOperationException("Forced failure after the invoice number was taken.");
        }
    }
}
