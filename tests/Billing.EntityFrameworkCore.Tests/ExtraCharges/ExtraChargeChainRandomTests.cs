using System.Globalization;
using Billing.EntityFrameworkCore.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using static Billing.EntityFrameworkCore.Tests.Infrastructure.ExtraChargeSeed;
using static Billing.EntityFrameworkCore.Tests.Infrastructure.InvoicingSeed;

namespace Billing.EntityFrameworkCore.Tests.ExtraCharges;

public sealed class ExtraChargeChainRandomTests : IClassFixture<PostgresFixture>
{
    private const int Steps = 25;
    private const int PlannedMonths = 8;
    private const int ClosedMonths = 5;
    private const int OneInFive = 5;

    private readonly PostgresFixture _postgres;
    private readonly List<string> _history = [];

    public ExtraChargeChainRandomTests(PostgresFixture postgres)
    {
        _postgres = postgres;
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    [InlineData(7)]
    [InlineData(8)]
    [InlineData(9)]
    [InlineData(10)]
    public async Task Chain_WithRandomChanges_BillsEachMonthAtMostOnceAndKeepsInvoices(int seed)
    {
        var random = new Random(seed);
        var accountId = await AccountAsync(_postgres);
        var created = new List<ExtraCharge> { await AddedAsync(_postgres, Monthly(accountId, "charge-0", 10m, January)) };
        var invoiced = new List<string>();
        var invoicedMonths = 0;
        var billedIds = new Dictionary<int, List<long>>();

        for (var step = 0; step < Steps; step++)
        {
            var target = created[random.Next(created.Count)];
            switch (step == Steps / 2 && invoicedMonths == 0 ? 0 : random.Next(OneInFive))
            {
                case 0 when invoicedMonths < ClosedMonths:
                    var due = Covered(await StoredAsync(_postgres, accountId), invoicedMonths + 1);
                    var invoice = await InvoiceAsync(_postgres, accountId, MonthOf(++invoicedMonths));
                    _history.Add($"invoice {invoicedMonths}");
                    Assert.Equal(due, invoice.Lines.Where(line => line.Code.ExtraChargeId is not null).Select(line => line.Code.ExtraChargeId ?? 0));
                    invoiced.Add(await InvoicedTextAsync(invoice.Id));
                    billedIds[invoicedMonths] = due;
                    break;
                case 1:
                    BillingMonth? end = random.Next(OneInFive) == 0 ? null : MonthOf(random.Next(1, PlannedMonths + 1));
                    _history.Add($"end {target.Id} {end} -> {(await EndAsync(_postgres, target, end)).Outcome}");
                    break;
                case 2 when (await StoredAsync(_postgres, accountId)).Count(charge => charge.RemovedAtUtc is null) > 1:
                    _history.Add($"remove {target.Id} -> {(await RemoveAsync(_postgres, target)).Outcome}");
                    break;
                default:
                    await ReplaceAsync(random, target, created);
                    break;
            }

            var stored = await StoredAsync(_postgres, accountId);
            var doubled = Enumerable.Range(1, PlannedMonths + 1).Where(month => Covered(stored, month).Count > 1).ToList();
            Assert.True(doubled.Count == 0, $"seed {seed}: months {string.Join(',', doubled)} are charged twice after: {string.Join("; ", _history)}");
            Assert.All(billedIds, billed => Assert.Equal(billed.Value, Covered(stored, billed.Key)));
        }

        Assert.True(created.Count > 1, $"seed {seed}: no replacement was saved in: {string.Join("; ", _history)}");
        Assert.NotEmpty(invoiced);
        Assert.Equal(invoiced, await InvoicedTextsAsync(accountId));
    }

    private static BillingMonth MonthOf(int month) => new(2027, month);

    private static List<long> Covered(IEnumerable<ExtraCharge> charges, int month)
    {
        var start = MonthOf(month).Start;
        return charges
            .Where(charge => charge.RemovedAtUtc is null)
            .Where(charge => charge.Kind == ChargeKind.OneOff
                ? charge.FirstMonth.Start == start
                : charge.FirstMonth.Start <= start && (charge.LastMonth is not { } last || last.Start >= start))
            .Select(charge => charge.Id)
            .ToList();
    }

    private async Task ReplaceAsync(Random random, ExtraCharge target, List<ExtraCharge> created)
    {
        var first = random.Next(1, PlannedMonths + 1);
        var name = $"charge-{created.Count}";
        var request = random.Next(OneInFive) == 0
            ? Once(target.AccountId, name, 10m, MonthOf(first))
            : Monthly(target.AccountId, name, 10m, MonthOf(first), random.Next(OneInFive) == 0 ? MonthOf(random.Next(first, PlannedMonths + 1)) : null);
        var before = await StoredAsync(_postgres, target.AccountId);
        var result = await AddAsync(_postgres, request with { ReplacesId = target.Id });
        _history.Add(string.Create(CultureInfo.InvariantCulture, $"replace {target.Id} from {first} {request.Kind} until {request.LastMonth?.Month} -> {result.Charge?.Id} {result.Outcome}"));
        if (result.Charge is not { } charge)
        {
            return;
        }

        created.Add(charge);
        var after = await StoredAsync(_postgres, target.AccountId);
        Assert.Equal([charge.Id], Covered(after, first));
        if (target.Kind == ChargeKind.PerPeriod)
        {
            Assert.All(Enumerable.Range(1, first - 1), month => Assert.Equal(Covered(before, month), Covered(after, month)));
        }
    }

    private async Task<string> InvoicedTextAsync(long invoiceId)
    {
        await using var context = _postgres.CreateContext();
        var lines = await context.InvoiceLines.AsNoTracking().Where(line => line.InvoiceId == invoiceId).OrderBy(line => line.Position).ToListAsync();
        return string.Join('|', lines.Select(line => string.Create(CultureInfo.InvariantCulture, $"{line.Code}:{line.Name}:{line.From}:{line.Net}")));
    }

    private async Task<List<string>> InvoicedTextsAsync(Guid accountId)
    {
        await using var context = _postgres.CreateContext();
        var ids = await context.IssuedInvoices.Where(invoice => invoice.AccountId == accountId).OrderBy(invoice => invoice.Month).Select(invoice => invoice.Id).ToListAsync();
        var texts = new List<string>();
        foreach (var id in ids)
        {
            texts.Add(await InvoicedTextAsync(id));
        }

        return texts;
    }
}
