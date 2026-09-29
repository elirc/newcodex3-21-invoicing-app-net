# 21. Invoicing App (.NET + React)

ASP.NET Core and React TypeScript learning clone for clients, invoices, tax rules, PDF generation, payment links, status tracking, and recurring invoices.

## What is inside

- Minimal API for clients, invoices, line items, tax calculations, status transitions, send actions, and recurring invoice materialization.
- React UI for invoice totals, status movement, and recurring schedule visibility.
- Docs covering money handling, server-side PDF rendering, jobs, and transition safety.

## Production architecture

- Store all money as integer minor units plus currency.
- Render PDFs server-side from trusted invoice snapshots.
- Send invoice email through a queued outbox and expose a public signed payment link.
- Drive recurring invoices with a worker such as BullMQ, Hangfire, Quartz, or a hosted service.

## Suggested next steps

1. Add EF Core tables for clients, invoice snapshots, payments, and recurring templates.
2. Add a PDF renderer abstraction with Playwright, QuestPDF, or wkhtmltopdf.
3. Add audit logs for every status transition.
4. Add tests for tax rounding and recurring invoice generation.
