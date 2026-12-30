# Dloizides.Billing

Generic metered billing for .NET: billing accounts, price schedules, append-only usage and seat ledgers, and rating.

The package knows charge kinds (one-off, per period, per unit, per seat-day), never the consuming product. The product supplies its own charge codes, its account ids and its actor. The tests run an invented second product (a parcel courier: per parcel, per depot) to prove the package stays generic.

| Package | Holds |
|---|---|
| `Dloizides.Billing` | domain types and the usage recorder port |
| `Dloizides.Billing.EntityFrameworkCore` | `BillingDbContext` in schema `billing`, migrations, the reject-mutation trigger on ledger tables |

## Status

0.1.0: accounts, price schedules, usage and seat ledgers with the reject-mutation trigger (SQLSTATE 23514), the idempotent usage recorder and the audit port.

0.4.0: the month close counts and sums usage in the database, one account at a time. Two changes for callers:

- `RatingInput.UsageEvents` is now empty; usage arrives in `RatingInput.UsageBuckets`. A custom `IRatingEngine` that reads only `UsageEvents` bills zero uses.
- Drafts returned by the month close are no longer tracked by the caller's context.

Next release: one reminder that cannot be sent no longer stops `DunningService.RunAsync`. It is logged, counted in `DunningRun.RemindersFailed` and tried again on the next run. An unreadable hold setting of one account is logged and counted in `DunningRun.HoldsFailed`; the other holds go on. An unreadable global hold setting makes the run throw `InvalidOperationException` after every account was tried. So does a run in which reminders or holds failed for two or more accounts and succeeded for none. A value the database refuses counts as that account's failure. Any other database, network, timeout or cancellation error still stops the run. When `RunAsync` throws, the caller gets no `DunningRun`, so no counts; what the run already did stays done, so the caller still saves the audit entries it wrote.

## Tests

```bash
dotnet test Billing.slnx
```

The EF Core tests start Postgres in a container (Testcontainers), so a Docker engine must be reachable.
