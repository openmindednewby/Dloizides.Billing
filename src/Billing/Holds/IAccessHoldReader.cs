namespace Billing;

/// <summary>Reads whether an account is on hold, for the consumer's access check and its /me response.</summary>
public interface IAccessHoldReader
{
    /// <summary>True while the account's last placed hold is not lifted.</summary>
    Task<bool> IsOnHoldAsync(Guid accountId, CancellationToken cancellationToken);

    /// <summary>The hold status with the account's overdue total.</summary>
    Task<HoldStatus> StatusAsync(Guid accountId, CancellationToken cancellationToken);
}
