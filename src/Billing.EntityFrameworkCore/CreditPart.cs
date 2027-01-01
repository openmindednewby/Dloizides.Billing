using Billing.Rating;

namespace Billing.EntityFrameworkCore;

internal sealed record CreditPart(CreditNoteOutcome? Refusal, decimal Quantity, decimal Net)
{
    private const int QuantityDecimals = 4;
    private const decimal SmallestQuantity = 0.0001m;

    public static CreditPart Left(InvoiceLine line, CreditedLine? before) =>
        new(Refusal: null, line.Quantity - (before?.Quantity ?? 0m), -(line.Net + (before?.Net ?? 0m)));

    public static decimal StoredQuantity(decimal quantity) => Math.Round(quantity, QuantityDecimals, MidpointRounding.AwayFromZero);

    public static CreditPart Of(CreditLineRequest want, InvoiceLine line, CreditedLine? before)
    {
        var left = Left(line, before);
        return want.Amount is { } amount ? OfAmount(want.Quantity, amount, line, left) : OfQuantity(want.Quantity, line.UnitAmount, left);
    }

    private static CreditPart Refused(CreditNoteOutcome outcome) => new(outcome, Quantity: 0m, Net: 0m);

    private static CreditPart OfQuantity(decimal quantity, decimal unitAmount, CreditPart left)
    {
        if (quantity <= 0m)
        {
            return Refused(CreditNoteOutcome.InvalidQuantity);
        }

        if (quantity > left.Quantity)
        {
            return Refused(CreditNoteOutcome.ExceedsInvoiced);
        }

        return quantity == left.Quantity
            ? left
            : new CreditPart(Refusal: null, quantity, Math.Max(CreditNoteMath.LineNet(new CreditQuantity(quantity, unitAmount)), left.Net));
    }

    private static CreditPart OfAmount(decimal quantity, decimal amount, InvoiceLine line, CreditPart left)
    {
        if (quantity != 0m)
        {
            return Refused(CreditNoteOutcome.InvalidQuantity);
        }

        if (amount <= 0m || Money.Round(amount) != amount)
        {
            return Refused(CreditNoteOutcome.InvalidAmount);
        }

        if (-amount < left.Net)
        {
            return Refused(CreditNoteOutcome.ExceedsInvoiced);
        }

        if (-amount == left.Net)
        {
            return left;
        }

        var share = StoredQuantity(line.Quantity * amount / line.Net);
        return new CreditPart(Refusal: null, Math.Max(0m, Math.Min(share, left.Quantity - SmallestQuantity)), -amount);
    }
}
