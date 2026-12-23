# Dloizides.Billing

Generic metered billing for .NET: billing accounts, price schedules, append-only usage and seat ledgers, and rating.

The package knows charge kinds (one-off, per period, per unit, per seat-day), never the consuming product. The product supplies its own charge codes, its account ids and its actor. The tests run an invented second product (a parcel courier: per parcel, per depot) to prove the package stays generic.

| Package | Holds |
|---|---|
| `Dloizides.Billing` | domain types and the usage recorder port |
| `Dloizides.Billing.EntityFrameworkCore` | `BillingDbContext` in schema `billing`, migrations, the reject-mutation trigger on ledger tables |

## Status

0.1.0 is in progress. The tests in `tests/` are the locked contract; the source follows.

## Tests

```bash
dotnet test Billing.slnx
```

The EF Core tests start Postgres in a container (Testcontainers), so a Docker engine must be reachable.
