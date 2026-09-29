# Invoicing App Upskill Notes

## Core patterns

- Store money as integers in the smallest currency unit, with a currency code on every monetary record.
- Calculate tax on the server using explicit rounding rules.
- Treat invoice PDFs as immutable snapshots of the invoice at send time.
- Use status transitions instead of arbitrary status updates.
- Generate recurring invoices from templates in a scheduled worker.

## Production checklist

- Audit every status transition.
- Make payment links signed and revocable.
- Queue email sends through an outbox.
- Keep PDF rendering server-side.
- Make recurring jobs idempotent for a given template and billing period.

## Interview prompts

- Why are floats dangerous for invoice totals?
- When should an invoice become overdue?
- How would you prevent duplicate recurring invoices?
- What should happen if email delivery fails after the invoice is marked sent?
