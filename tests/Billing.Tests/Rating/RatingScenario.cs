using Billing.Rating;

namespace Billing.Tests.Rating;

internal sealed class RatingScenario
{
    public static readonly Guid AccountId = Guid.Parse("7d1c2a4e-5b6f-4c3d-9e8a-1f2b3c4d5e6f");
    public static readonly Actor Master = new("price-setter", Guid.Parse("0b9e8d7c-6a5f-4e3d-8c2b-1a0f9e8d7c6b"));
    public static readonly DateOnly LedgerStart = new(2027, 1, 1);
    public static readonly ChargeCode Item = ChargeCode.Unit("item");
    public static readonly VatTreatment Standard19 = new(VatTreatmentKind.Standard, 0.19m, null);

    private readonly List<PriceSchedule> _prices = [];
    private readonly List<BillingSetting> _settings = [];
    private readonly List<UsageEvent> _usage = [];
    private readonly List<SeatChange> _seatChanges = [];
    private readonly List<HoldInterval> _holds = [];
    private readonly List<BillingMonth> _invoiced = [];
    private readonly List<ExtraCharge> _extraCharges = [];
    private readonly DateOnly _activation;
    private VatTreatment? _vat = Standard19;
    private long _nextRowId = 1;

    private RatingScenario(DateOnly activation)
    {
        _activation = activation;
        _settings.Add(Setting(BillingSettingKeys.LedgerStart, "\"2027-01-01\"", new DateOnly(2026, 12, 1), SettingScope.Global));
    }

    public static RatingScenario ActivatedOn(DateOnly activation) => new(activation);

    public static RatingScenario Professional(DateOnly activation) =>
        new RatingScenario(activation)
            .Price(ChargeCode.Fee, 2000m, activation)
            .Price(ChargeCode.Seat, 50m, activation)
            .Price(Item, 2.00m, activation);

    public RatingScenario Price(ChargeCode code, decimal amount, DateOnly effectiveFrom)
    {
        _prices.Add(new PriceSchedule { Id = _nextRowId++, AccountId = AccountId, Code = code, UnitAmount = amount, EffectiveFrom = effectiveFrom, SetBy = Master });
        return this;
    }

    public RatingScenario Mode(PartMonthMode mode, DateOnly effectiveFrom)
    {
        _settings.Add(Setting(BillingSettingKeys.PartMonthMode, $"\"{mode}\"", effectiveFrom, SettingScope.Account));
        return this;
    }

    public RatingScenario Seats(int count, DateTime openedUtc)
    {
        for (var seat = 1; seat <= count; seat++)
        {
            SeatChange($"seat-{seat}", SeatChangeKind.Open, openedUtc);
        }

        return this;
    }

    public RatingScenario SeatChange(string seatId, SeatChangeKind kind, DateTime atUtc)
    {
        _seatChanges.Add(new SeatChange { Id = _nextRowId++, AccountId = AccountId, SeatId = seatId, Kind = kind, AtUtc = atUtc, Actor = Master, Channel = "app" });
        return this;
    }

    public RatingScenario Units(int count, DateTime occurredAtUtc, decimal unitPriceInForce) => Units(Item, count, occurredAtUtc, unitPriceInForce);

    public RatingScenario Units(ChargeCode code, int count, DateTime occurredAtUtc, decimal unitPriceInForce)
    {
        for (var unit = 0; unit < count; unit++)
        {
            var id = _nextRowId++;
            _usage.Add(new UsageEvent
            {
                Id = id,
                AccountId = AccountId,
                Code = code,
                SubjectId = $"subject-{id}",
                Actor = Master,
                Channel = "app",
                OccurredAtUtc = occurredAtUtc,
                UnitPriceInForce = unitPriceInForce,
            });
        }

        return this;
    }

    public RatingScenario Hold(DateTime fromUtc, DateTime? toUtc)
    {
        _holds.Add(new HoldInterval(fromUtc, toUtc));
        return this;
    }

    public RatingScenario Invoiced(int year, int month)
    {
        _invoiced.Add(new BillingMonth(year, month));
        return this;
    }

    public RatingScenario Once(long id, string name, decimal amount, BillingMonth month) =>
        Extra(new ExtraCharge { Id = id, OperationId = Guid.NewGuid(), AccountId = AccountId, Name = name, Amount = amount, Kind = ChargeKind.OneOff, FirstMonth = month, AddedBy = Master, AddedAtUtc = Utc(2026, 12, 1) });

    public RatingScenario Monthly(long id, string name, decimal amount, BillingMonth firstMonth, BillingMonth? lastMonth = null, DateTime? removedAtUtc = null) =>
        Extra(new ExtraCharge { Id = id, OperationId = Guid.NewGuid(), AccountId = AccountId, Name = name, Amount = amount, Kind = ChargeKind.PerPeriod, FirstMonth = firstMonth, LastMonth = lastMonth, RemovedAtUtc = removedAtUtc, AddedBy = Master, AddedAtUtc = Utc(2026, 12, 1) });

    public RatingScenario Vat(VatTreatment? treatment)
    {
        _vat = treatment;
        return this;
    }

    public RatingInput For(int year, int month) => new()
    {
        AccountId = AccountId,
        Month = new BillingMonth(year, month),
        ActivationDate = _activation,
        Prices = _prices.ToList(),
        Settings = _settings.ToList(),
        UsageEvents = _usage.ToList(),
        SeatChanges = _seatChanges.ToList(),
        Holds = _holds.ToList(),
        InvoicedMonths = _invoiced.ToList(),
        ExtraCharges = _extraCharges.ToList(),
        Vat = _vat,
    };

    public static RatedPeriod Rate(RatingInput input) => new RatingEngine().Rate(input);

    public static decimal NetOf(RatedPeriod period, ChargeCode code) =>
        period.Lines.Where(line => line.Code == code).Sum(line => line.Net);

    public static DateTime Utc(int year, int month, int day, int hour = 0, int minute = 0, int second = 0) =>
        new(year, month, day, hour, minute, second, DateTimeKind.Utc);

    private RatingScenario Extra(ExtraCharge charge)
    {
        _extraCharges.Add(charge);
        return this;
    }

    private static BillingSetting Setting(string key, string valueJson, DateOnly effectiveFrom, SettingScope scope) => new()
    {
        Key = key,
        ValueJson = valueJson,
        EffectiveFrom = effectiveFrom,
        Scope = scope,
        AccountId = scope == SettingScope.Account ? AccountId : null,
        SetBy = Master,
    };
}
