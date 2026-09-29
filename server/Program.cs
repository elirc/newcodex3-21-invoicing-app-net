var builder = WebApplication.CreateBuilder(args);
builder.Services.AddCors(options => options.AddDefaultPolicy(policy => policy.AllowAnyHeader().AllowAnyMethod().AllowAnyOrigin()));
var app = builder.Build();
app.UseCors();

var clients = new List<Client>
{
    new("cl-1", "Northwind Labs", "ap@northwind.example"),
    new("cl-2", "Contoso Design", "finance@contoso.example")
};
var invoices = new List<Invoice>
{
    new("inv-1001", "cl-1", "USD", InvoiceStatus.Draft, new DateOnly(2026, 7, 30), new List<InvoiceLine>
    {
        new("Discovery workshop", 1, 150000, 0),
        new("Implementation sprint", 2, 425000, 875)
    }, null, DateTimeOffset.UtcNow.AddDays(-2))
};
var recurring = new List<RecurringInvoiceTemplate>
{
    new("rec-1", "cl-2", "Monthly support retainer", 275000, "USD", RecurrenceCadence.Monthly, new DateOnly(2026, 8, 1))
};

app.MapGet("/api/clients", () => Results.Ok(clients));
app.MapPost("/api/clients", (CreateClientRequest request) =>
{
    var client = new Client($"cl-{clients.Count + 1}", request.Name, request.BillingEmail);
    clients.Add(client);
    return Results.Created($"/api/clients/{client.Id}", client);
});

app.MapGet("/api/invoices", () => Results.Ok(invoices.Select(ToSummary)));

app.MapGet("/api/invoices/{invoiceId}", (string invoiceId) =>
{
    var invoice = invoices.FirstOrDefault(item => item.Id == invoiceId);
    return invoice is null ? Results.NotFound() : Results.Ok(new InvoiceDetail(invoice, CalculateTotals(invoice), BuildPaymentLink(invoice)));
});

app.MapPost("/api/invoices", (CreateInvoiceRequest request) =>
{
    if (!clients.Any(client => client.Id == request.ClientId)) return Results.BadRequest("Unknown client.");
    var invoice = new Invoice($"inv-{1000 + invoices.Count + 1}", request.ClientId, request.Currency, InvoiceStatus.Draft, request.DueDate, request.Lines.ToList(), null, DateTimeOffset.UtcNow);
    invoices.Add(invoice);
    return Results.Created($"/api/invoices/{invoice.Id}", new InvoiceDetail(invoice, CalculateTotals(invoice), BuildPaymentLink(invoice)));
});

app.MapPost("/api/invoices/{invoiceId}/send", (string invoiceId) =>
{
    var invoice = invoices.FirstOrDefault(item => item.Id == invoiceId);
    if (invoice is null) return Results.NotFound();
    if (invoice.Status != InvoiceStatus.Draft) return Results.Conflict("Only draft invoices can be sent.");

    invoice.Status = InvoiceStatus.Sent;
    invoice.SentAt = DateTimeOffset.UtcNow;
    return Results.Ok(new SendInvoiceResult(invoice.Id, BuildPaymentLink(invoice), "email-outbox-queued", RenderPdfJobId(invoice.Id)));
});

app.MapPost("/api/invoices/{invoiceId}/mark-paid", (string invoiceId) =>
{
    var invoice = invoices.FirstOrDefault(item => item.Id == invoiceId);
    if (invoice is null) return Results.NotFound();
    if (invoice.Status is InvoiceStatus.Draft or InvoiceStatus.Void) return Results.Conflict("Invoice cannot be paid from the current status.");
    invoice.Status = InvoiceStatus.Paid;
    return Results.Ok(ToSummary(invoice));
});

app.MapPost("/api/recurring/run", () =>
{
    var generated = new List<InvoiceSummary>();
    foreach (var template in recurring.Where(item => item.NextRunOn <= DateOnly.FromDateTime(DateTime.UtcNow)).ToList())
    {
        var invoice = new Invoice($"inv-{1000 + invoices.Count + 1}", template.ClientId, template.Currency, InvoiceStatus.Draft, DateOnly.FromDateTime(DateTime.UtcNow.AddDays(14)), new List<InvoiceLine>
        {
            new(template.Description, 1, template.AmountCents, 0)
        }, template.Id, DateTimeOffset.UtcNow);
        invoices.Add(invoice);
        template.NextRunOn = template.Cadence == RecurrenceCadence.Monthly ? template.NextRunOn.AddMonths(1) : template.NextRunOn.AddDays(7);
        generated.Add(ToSummary(invoice));
    }

    return Results.Ok(generated);
});

app.Run();

InvoiceSummary ToSummary(Invoice invoice)
{
    var totals = CalculateTotals(invoice);
    return new InvoiceSummary(invoice.Id, invoice.ClientId, invoice.Status, invoice.DueDate, totals.TotalCents, invoice.Currency);
}

InvoiceTotals CalculateTotals(Invoice invoice)
{
    var subtotal = invoice.Lines.Sum(line => line.Quantity * line.UnitPriceCents);
    var tax = invoice.Lines.Sum(line => (int)Math.Round(line.Quantity * line.UnitPriceCents * (line.TaxBasisPoints / 10000m), MidpointRounding.AwayFromZero));
    return new InvoiceTotals(subtotal, tax, subtotal + tax);
}

static string BuildPaymentLink(Invoice invoice) => $"https://pay.example.test/invoices/{invoice.Id}?token={Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(invoice.Id))}";
static string RenderPdfJobId(string invoiceId) => $"pdf-job-{invoiceId}";

record Client(string Id, string Name, string BillingEmail);
class Invoice(string id, string clientId, string currency, InvoiceStatus status, DateOnly dueDate, List<InvoiceLine> lines, string? recurringTemplateId, DateTimeOffset createdAt)
{
    public string Id { get; } = id;
    public string ClientId { get; } = clientId;
    public string Currency { get; } = currency;
    public InvoiceStatus Status { get; set; } = status;
    public DateOnly DueDate { get; } = dueDate;
    public List<InvoiceLine> Lines { get; } = lines;
    public string? RecurringTemplateId { get; } = recurringTemplateId;
    public DateTimeOffset CreatedAt { get; } = createdAt;
    public DateTimeOffset? SentAt { get; set; }
}
record InvoiceLine(string Description, int Quantity, int UnitPriceCents, int TaxBasisPoints);
class RecurringInvoiceTemplate(string id, string clientId, string description, int amountCents, string currency, RecurrenceCadence cadence, DateOnly nextRunOn)
{
    public string Id { get; } = id;
    public string ClientId { get; } = clientId;
    public string Description { get; } = description;
    public int AmountCents { get; } = amountCents;
    public string Currency { get; } = currency;
    public RecurrenceCadence Cadence { get; } = cadence;
    public DateOnly NextRunOn { get; set; } = nextRunOn;
}
record InvoiceTotals(int SubtotalCents, int TaxCents, int TotalCents);
record InvoiceSummary(string Id, string ClientId, InvoiceStatus Status, DateOnly DueDate, int TotalCents, string Currency);
record InvoiceDetail(Invoice Invoice, InvoiceTotals Totals, string PaymentLink);
record CreateClientRequest(string Name, string BillingEmail);
record CreateInvoiceRequest(string ClientId, string Currency, DateOnly DueDate, InvoiceLine[] Lines);
record SendInvoiceResult(string InvoiceId, string PaymentLink, string EmailStatus, string PdfJobId);
enum InvoiceStatus { Draft, Sent, Paid, Overdue, Void }
enum RecurrenceCadence { Weekly, Monthly }
