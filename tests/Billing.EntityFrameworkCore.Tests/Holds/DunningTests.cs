using Billing.EntityFrameworkCore.Tests.Infrastructure;
using static Billing.EntityFrameworkCore.Tests.Infrastructure.InvoicingSeed;
using static Billing.EntityFrameworkCore.Tests.Infrastructure.MoneySeed;

namespace Billing.EntityFrameworkCore.Tests.Holds;

public sealed class DunningTests : IClassFixture<PostgresFixture>
{
    private readonly PostgresFixture _postgres;

    public DunningTests(PostgresFixture postgres)
    {
        _postgres = postgres;
    }

    [Fact]
    public async Task AC_H1_Dunning_DuePlus7_FirstReminderSent()
    {
        var invoice = await IssuedInvoiceAsync(_postgres, units: 0);
        var sender = new RecordingReminderSender();

        await DunAsync(_postgres, invoice.DueDate.AddDays(7), sender);

        var reminder = Assert.Single(sender.For(invoice.AccountId));
        Assert.Equal(invoice.Id, reminder.InvoiceId);
        Assert.Equal(invoice.Number, reminder.InvoiceNumber);
        Assert.Equal(7, reminder.DaysAfterDue);
    }

    [Fact]
    public async Task AC_H1_Dunning_DuePlus14AfterFirst_SecondReminderSent()
    {
        var invoice = await IssuedInvoiceAsync(_postgres, units: 0);
        await DunAsync(_postgres, invoice.DueDate.AddDays(7));
        var sender = new RecordingReminderSender();

        await DunAsync(_postgres, invoice.DueDate.AddDays(14), sender);

        var reminder = Assert.Single(sender.For(invoice.AccountId));
        Assert.Equal(14, reminder.DaysAfterDue);
    }

    [Fact]
    public async Task AC_H1_Dunning_SameDayTwice_NoSecondReminder()
    {
        var invoice = await IssuedInvoiceAsync(_postgres, units: 0);
        await DunAsync(_postgres, invoice.DueDate.AddDays(7));
        var sender = new RecordingReminderSender();

        await DunAsync(_postgres, invoice.DueDate.AddDays(7), sender);

        Assert.Empty(sender.For(invoice.AccountId));
    }

    [Fact]
    public async Task AC_H1_Dunning_RunMissedDuePlus7_ReminderSentNextRun()
    {
        var invoice = await IssuedInvoiceAsync(_postgres, units: 0);
        var sender = new RecordingReminderSender();

        await DunAsync(_postgres, invoice.DueDate.AddDays(9), sender);

        var reminder = Assert.Single(sender.For(invoice.AccountId));
        Assert.Equal(7, reminder.DaysAfterDue);
    }

    [Fact]
    public async Task AC_H1_Dunning_DuePlus6_NoReminder()
    {
        var invoice = await IssuedInvoiceAsync(_postgres, units: 0);
        var sender = new RecordingReminderSender();

        await DunAsync(_postgres, invoice.DueDate.AddDays(6), sender);

        Assert.Empty(sender.For(invoice.AccountId));
    }

    [Fact]
    public async Task AC_H1_Dunning_PaidInvoice_NoReminder()
    {
        var invoice = await IssuedInvoiceAsync(_postgres, units: 0);
        await PayAsync(_postgres, new PaymentRequest(invoice.Id, invoice.DueDate, invoice.Gross, "BANK-REF-H1"));
        var sender = new RecordingReminderSender();

        await DunAsync(_postgres, invoice.DueDate.AddDays(7), sender);

        Assert.Empty(sender.For(invoice.AccountId));
    }

    [Fact]
    public async Task AC_H2_Dunning_DuePlus30_HoldPlacedBySystem()
    {
        var invoice = await IssuedInvoiceAsync(_postgres, units: 0);

        await DunAsync(_postgres, invoice.DueDate.AddDays(30));

        var placed = Assert.Single(await HoldEventsAsync(_postgres, invoice.AccountId));
        Assert.Equal(AccessHoldEventKind.Placed, placed.Kind);
        Assert.Equal(HoldReason.NonPayment, placed.Reason);
        Assert.Equal("system", placed.Actor.UserId);
        Assert.Equal(DunningService.SystemActor, placed.Actor);
        Assert.True(await IsOnHoldAsync(_postgres, invoice.AccountId, invoice.DueDate.AddDays(30)));
    }

    [Fact]
    public async Task AC_H2_Dunning_DuePlus29_NoHold()
    {
        var invoice = await IssuedInvoiceAsync(_postgres, units: 0);

        await DunAsync(_postgres, invoice.DueDate.AddDays(29));

        Assert.Empty(await HoldEventsAsync(_postgres, invoice.AccountId));
        Assert.False(await IsOnHoldAsync(_postgres, invoice.AccountId, invoice.DueDate.AddDays(29)));
    }

    [Fact]
    public async Task AC_H2_Dunning_OnHoldRunAgain_NoSecondHoldEvent()
    {
        var invoice = await IssuedInvoiceAsync(_postgres, units: 0);
        await DunAsync(_postgres, invoice.DueDate.AddDays(30));

        await DunAsync(_postgres, invoice.DueDate.AddDays(31));

        Assert.Single(await HoldEventsAsync(_postgres, invoice.AccountId));
    }

    [Fact]
    public async Task AC_H3_Dunning_PostponedPastDuePlus30_NoHoldUntilDate()
    {
        var invoice = await IssuedInvoiceAsync(_postgres, units: 0);
        await PostponeAsync(_postgres, invoice.AccountId, until: invoice.DueDate.AddDays(40), "pays on the 10th, agreed by phone", invoice.DueDate.AddDays(20));

        await DunAsync(_postgres, invoice.DueDate.AddDays(30));

        Assert.False(await IsOnHoldAsync(_postgres, invoice.AccountId, invoice.DueDate.AddDays(30)));
        Assert.DoesNotContain(await HoldEventsAsync(_postgres, invoice.AccountId), row => row.Kind == AccessHoldEventKind.Placed);
    }

    [Fact]
    public async Task AC_H3_Dunning_AfterPostponeDate_HoldPlaced()
    {
        var invoice = await IssuedInvoiceAsync(_postgres, units: 0);
        await PostponeAsync(_postgres, invoice.AccountId, until: invoice.DueDate.AddDays(40), "pays on the 10th, agreed by phone", invoice.DueDate.AddDays(20));

        await DunAsync(_postgres, invoice.DueDate.AddDays(41));

        Assert.True(await IsOnHoldAsync(_postgres, invoice.AccountId, invoice.DueDate.AddDays(41)));
    }

    [Fact]
    public async Task AC_H4_Dunning_AutoBlockOffForAccount_NoHold()
    {
        var invoice = await IssuedInvoiceAsync(_postgres, units: 0);
        await using (var seed = _postgres.CreateContext())
        {
            seed.BillingSettings.Add(new BillingSetting { Key = BillingSettingKeys.AutoBlock, ValueJson = "false", EffectiveFrom = January1, Scope = SettingScope.Account, AccountId = invoice.AccountId, SetBy = Issuer });
            await seed.SaveChangesAsync();
        }

        await DunAsync(_postgres, invoice.DueDate.AddDays(30));

        Assert.Empty(await HoldEventsAsync(_postgres, invoice.AccountId));
    }

    [Fact]
    public async Task AC_H4_Dunning_AutoBlockOffForOtherAccount_HoldPlaced()
    {
        var invoice = await IssuedInvoiceAsync(_postgres, units: 0);
        var other = await IssuedInvoiceAsync(_postgres, units: 0);
        await using (var seed = _postgres.CreateContext())
        {
            seed.BillingSettings.Add(new BillingSetting { Key = BillingSettingKeys.AutoBlock, ValueJson = "false", EffectiveFrom = January1, Scope = SettingScope.Account, AccountId = other.AccountId, SetBy = Issuer });
            await seed.SaveChangesAsync();
        }

        await DunAsync(_postgres, invoice.DueDate.AddDays(30));

        Assert.True(await IsOnHoldAsync(_postgres, invoice.AccountId, invoice.DueDate.AddDays(30)));
    }

    [Fact]
    public async Task PlaceHoldAsync_WhenDuePlus30_PlacesSystemNonPaymentHold()
    {
        var invoice = await IssuedInvoiceAsync(_postgres, units: 0);

        var placed = await PlaceHoldAsync(_postgres, invoice.AccountId, invoice.DueDate.AddDays(30));

        Assert.True(placed);
        var row = Assert.Single(await HoldEventsAsync(_postgres, invoice.AccountId));
        Assert.Equal(AccessHoldEventKind.Placed, row.Kind);
        Assert.Equal(HoldReason.NonPayment, row.Reason);
        Assert.Equal(DunningService.SystemActor, row.Actor);
    }

    [Fact]
    public async Task PlaceHoldAsync_WhenDuePlus29_PlacesNoHold()
    {
        var invoice = await IssuedInvoiceAsync(_postgres, units: 0);

        var placed = await PlaceHoldAsync(_postgres, invoice.AccountId, invoice.DueDate.AddDays(29));

        Assert.False(placed);
        Assert.Empty(await HoldEventsAsync(_postgres, invoice.AccountId));
    }

    [Fact]
    public async Task PlaceHoldAsync_WhenOtherAccountOverdue_HoldsOnlyTheNamedAccount()
    {
        var invoice = await IssuedInvoiceAsync(_postgres, units: 0);
        var other = await IssuedInvoiceAsync(_postgres, units: 0);

        await PlaceHoldAsync(_postgres, invoice.AccountId, invoice.DueDate.AddDays(30));

        Assert.Empty(await HoldEventsAsync(_postgres, other.AccountId));
    }

    [Fact]
    public async Task PlaceHoldAsync_WhenAlreadyOnHold_ReturnsFalse()
    {
        var invoice = await IssuedInvoiceAsync(_postgres, units: 0);
        await PlaceHoldAsync(_postgres, invoice.AccountId, invoice.DueDate.AddDays(30));

        var placed = await PlaceHoldAsync(_postgres, invoice.AccountId, invoice.DueDate.AddDays(31));

        Assert.False(placed);
        Assert.Single(await HoldEventsAsync(_postgres, invoice.AccountId));
    }
}
