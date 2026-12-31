using System.Data.Common;
using System.Net.Sockets;
using Npgsql;

namespace Billing.EntityFrameworkCore;

internal static class DependencyFailure
{
    private const string DataException = "22";
    private const string ConstraintViolation = "23";

    public static bool Is(Exception exception)
    {
        for (var cause = exception; cause is not null; cause = cause.InnerException)
        {
            if (cause is PostgresException refused && IsRefusedValue(refused.SqlState))
            {
                return false;
            }

            if (cause is DbException or HttpRequestException or SocketException or IOException or TimeoutException or OperationCanceledException)
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsRefusedValue(string sqlState) =>
        sqlState.StartsWith(DataException, StringComparison.Ordinal) || sqlState.StartsWith(ConstraintViolation, StringComparison.Ordinal);
}
