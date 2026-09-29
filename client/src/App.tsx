import { useMemo, useState } from "react";

type InvoiceStatus = "Draft" | "Sent" | "Paid" | "Overdue";
type Line = { description: string; quantity: number; unitPriceCents: number; taxBasisPoints: number };

const money = (cents: number) => new Intl.NumberFormat("en-US", { style: "currency", currency: "USD" }).format(cents / 100);

export default function App() {
  const [status, setStatus] = useState<InvoiceStatus>("Draft");
  const [lines] = useState<Line[]>([
    { description: "Discovery workshop", quantity: 1, unitPriceCents: 150000, taxBasisPoints: 0 },
    { description: "Implementation sprint", quantity: 2, unitPriceCents: 425000, taxBasisPoints: 875 }
  ]);

  const totals = useMemo(() => {
    const subtotal = lines.reduce((sum, line) => sum + line.quantity * line.unitPriceCents, 0);
    const tax = lines.reduce((sum, line) => sum + Math.round(line.quantity * line.unitPriceCents * (line.taxBasisPoints / 10000)), 0);
    return { subtotal, tax, total: subtotal + tax };
  }, [lines]);

  return (
    <main>
      <header>
        <div>
          <p>Invoice inv-1001</p>
          <h1>Northwind Labs</h1>
        </div>
        <span className={status.toLowerCase()}>{status}</span>
      </header>

      <section className="invoice">
        {lines.map((line) => (
          <article key={line.description}>
            <div>
              <strong>{line.description}</strong>
              <small>{line.quantity} x {money(line.unitPriceCents)}</small>
            </div>
            <span>{money(line.quantity * line.unitPriceCents)}</span>
          </article>
        ))}

        <dl>
          <div><dt>Subtotal</dt><dd>{money(totals.subtotal)}</dd></div>
          <div><dt>Tax</dt><dd>{money(totals.tax)}</dd></div>
          <div><dt>Total</dt><dd>{money(totals.total)}</dd></div>
        </dl>
      </section>

      <footer>
        <button onClick={() => setStatus("Sent")} disabled={status !== "Draft"}>Send invoice</button>
        <button onClick={() => setStatus("Paid")} disabled={status === "Draft" || status === "Paid"}>Mark paid</button>
        <p>Recurring job: next monthly retainer materializes on Aug 1, 2026.</p>
      </footer>
    </main>
  );
}
