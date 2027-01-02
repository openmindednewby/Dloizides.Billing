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

0.6.0: extra charges. A named amount is billed once or every month, on its own line, after the other lines of its month.

- `ExtraChargeService` adds, replaces, ends and removes them, writes the audit and recalculates open drafts. `ExtraChargeReader` lists them.
- Their codes are `once:id` and `monthly:id`. Rated, invoice and credit note lines have an optional `Name`; it is null for the other codes.
- A caller that builds its own `RatingInput` must fill `ExtraCharges` from `ExtraChargeReader.ForRatingAsync`, or its total differs from the invoice. A custom `IRatingEngine` must rate them.
- Charges that replace each other form a chain with at most one charge per month. Only its last living charge can be replaced, reopened or ended later; otherwise the outcome is `AlreadyReplaced`. Removing a replacement does not bring the earlier charge back: `ExtraChargeResult.StaysEnded` names it.
- A repeated credit note operation id must ask for the same lines and amounts, else the outcome is `Conflict`.
- `ChargeCode.ExtraChargeKind` says once or every month for a stored line; it is null for the other codes.
- `CreditLineRequest.OfAmount` credits a net amount in cents instead of a quantity. Such a note line keeps a rounded share as `Quantity`, so print its `Net`, not quantity times unit amount. `InvoiceBalanceReader.LineCreditsAsync` reads what was credited and what is left of each line.
- Older versions cannot read a draft or invoice that holds an extra charge.

0.6.1: corrections. No signature changed.

- `ExtraChargeResult.StaysEnded` names the earlier charge also when the removed charge was in the middle of the chain. That charge can be reopened only when nothing later in the chain is living.
- Invoice PDF: the headings of the number columns end above their numbers, the totals end at the edge of the table, and the labels in the payment box start where their values start. The same invoice gives other bytes than with 0.6.0, so compare a stored PDF only with its own checksum.

## Tests

```bash
dotnet test Billing.slnx
```

The EF Core tests start Postgres in a container (Testcontainers), so a Docker engine must be reachable.
