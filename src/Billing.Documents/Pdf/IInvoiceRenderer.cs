namespace Billing.Documents;

/// <summary>Renders an invoice document to PDF bytes.</summary>
public interface IInvoiceRenderer
{
    /// <summary>Returns the same PDF bytes every time it is given the same invoice.</summary>
    byte[] Render(InvoiceDocument invoice);
}
