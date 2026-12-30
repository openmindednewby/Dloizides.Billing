using System.Data.Common;
using System.Net.Sockets;

namespace Billing.EntityFrameworkCore;

internal static class DependencyFailure
{
    public static bool Is(Exception exception)
    {
        for (var cause = exception; cause is not null; cause = cause.InnerException)
        {
            if (cause is DbException or HttpRequestException or SocketException or IOException or TimeoutException or OperationCanceledException)
            {
                return true;
            }
        }

        return false;
    }
}
