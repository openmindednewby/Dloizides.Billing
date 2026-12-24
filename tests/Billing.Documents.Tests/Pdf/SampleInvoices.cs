namespace Billing.Documents.Tests.Pdf;

internal static class SampleInvoices
{
    public static InvoiceDocument Example2() => new()
    {
        DocumentType = "Invoice",
        Issuer = new InvoiceParty("Northwind Test Issuer Ltd", "12 Market Street, 1010 Old Town", "VAT-1234567", "REG-778899"),
        Customer = new InvoiceParty("Contoso Sample Customer Ltd", "8 Hill Avenue, 2020 New Town", "VAT-7654321", null),
        Number = "FR-2027-0001",
        IssueDate = new DateOnly(2027, 2, 1),
        PeriodFrom = new DateOnly(2027, 1, 1),
        PeriodTo = new DateOnly(2027, 1, 31),
        DueDate = new DateOnly(2027, 3, 3),
        PlanName = "Professional",
        Lines =
        [
            new InvoiceDocumentLine("Setup", 1m, 15000.00m, 15000.00m),
            new InvoiceDocumentLine("Monthly fee", 1m, 2000.00m, 2000.00m),
            new InvoiceDocumentLine("Seats", 25m, 50.00m, 1250.00m),
            new InvoiceDocumentLine("Records", 1500m, 2.00m, 3000.00m),
        ],
        Subtotal = 21250.00m,
        VatRate = 0.19m,
        VatAmount = 4037.50m,
        VatText = null,
        Total = 25287.50m,
        Currency = "EUR",
        Bank = new BankDetails("CY17 0020 0128 0000 0012 0052 7600", "TESTCY2N"),
        PaymentReference = "FR-2027-0001",
        RecordsNote = "Every charge behind this invoice is listed in the CSV export.",
        Contact = "billing@issuer.example",
    };
}
