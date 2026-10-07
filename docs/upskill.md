# Invoicing App (.NET) Upskill Notes

This is the ASP.NET Core minimal API + React twin of the TypeScript `21-invoicing-app` (repo `elirc/newcodex3-21-invoicing-app`). The whole server is one file, [Program.cs](../server/Program.cs), with in-memory `List<T>` storage. Read it top to bottom in one sitting, then use the exercises below.

## What Is Actually Here

- [Invoicing.Api.csproj](../server/Invoicing.Api.csproj) targets `net8.0` with the Web SDK and **no package references**: no EF Core, no PDF library, no email client, no job scheduler. In principle `dotnet run --project server` needs only the .NET 8 SDK; this was not run.
- Data lives in three lists seeded at startup ([Program.cs](../server/Program.cs#L6-L22)): 2 clients, 1 draft invoice, 1 monthly recurring template. Everything resets on restart.
- There is no authentication or ownership. Every endpoint is anonymous, and CORS allows any origin ([Program.cs](../server/Program.cs#L2)).
- The React client ([App.tsx](../client/src/App.tsx)) is a static mock with hard-coded lines; it never calls the API.

The README describes the target production architecture (EF Core, outbox, PDF renderer, Hangfire/Quartz). Treat that as the roadmap, not as current code.

## Endpoint Map

| Method + path | Lines | Behavior |
| --- | --- | --- |
| `GET /api/clients` | [L24](../server/Program.cs#L24) | List clients |
| `POST /api/clients` | [L25-L30](../server/Program.cs#L25-L30) | Add client; id is `cl-{Count+1}`; no validation |
| `GET /api/invoices` | [L32](../server/Program.cs#L32) | Summaries with computed totals |
| `GET /api/invoices/{id}` | [L34-L38](../server/Program.cs#L34-L38) | Detail + totals + payment link, 404 if missing |
| `POST /api/invoices` | [L40-L46](../server/Program.cs#L40-L46) | 400 for unknown client; otherwise creates `Draft` with id `inv-{1000+Count+1}` |
| `POST /api/invoices/{id}/send` | [L48-L57](../server/Program.cs#L48-L57) | Only from `Draft` (else 409); returns link, the literal string `"email-outbox-queued"`, and a fake PDF job id |
| `POST /api/invoices/{id}/mark-paid` | [L59-L66](../server/Program.cs#L59-L66) | Rejects only `Draft` and `Void` (409) |
| `POST /api/recurring/run` | [L68-L83](../server/Program.cs#L68-L83) | Materializes due templates into draft invoices |

## Compared With The TypeScript Twin

| Concern | TypeScript twin | This .NET twin |
| --- | --- | --- |
| Storage | Prisma + PostgreSQL | In-memory lists |
| Tax | One rate per client region (`TaxRule`), rounded once on the taxable sum | `TaxBasisPoints` per line, rounded **per line** with `MidpointRounding.AwayFromZero` ([L93-L98](../server/Program.cs#L93-L98)) |
| Totals | Stored on the invoice at create time | Recomputed on every read |
| Status policy | Transition table with roles | Inline `if` checks in two endpoints; `Overdue` and `Void` exist in the enum ([L133](../server/Program.cs#L133)) but nothing sets them |
| Payment token | 32 random bytes | Base64 of the invoice id ([L100](../server/Program.cs#L100)), so anyone can compute it |
| PDF / email | pdfkit and Resend calls | Strings only: `RenderPdfJobId` and `"email-outbox-queued"` |
| Recurring | BullMQ worker (never started) | Manual `POST /api/recurring/run`; cadence is `Monthly` or `Weekly` only |
| Auth | Header-based demo user, owner filters | None |

## Findings Worth Discussing

- **`mark-paid` is not idempotent-safe:** `Paid -> Paid` is allowed because only `Draft` and `Void` are rejected ([L63](../server/Program.cs#L63)). There is also no `PaidAt`.
- **Guessable payment link:** `inv-1001` always yields token `aW52LTEwMDE=`.
- **No line validation:** `CreateInvoiceRequest` ([L131](../server/Program.cs#L131)) accepts empty, zero, or negative lines; the TS twin's zod schema rejects them.
- **Recurring catch-up:** each run advances `NextRunOn` by one period only ([L78](../server/Program.cs#L78)), so a template that missed three months needs three calls. Any cadence that is not `Monthly` is treated as weekly.
- **Thread safety:** `List<T>` is shared by concurrent requests, and ids come from `Count`. Fine for a demo, unsafe under load.
- **Client mock drift:** the UI's `Mark paid` is disabled in `Draft` (matching the server), but the UI rounds with `Math.round` on a float (`taxBasisPoints / 10000`) while the server uses `decimal`.

## Exercises

Each exercise has a **Check** you can run against the code as it is (no `dotnet` needed).

1. **Compute the seeded invoice totals.** Goal: predict what `GET /api/invoices/inv-1001` returns for totals.
   **Check:** `node -e 'const L=[{q:1,c:150000,b:0},{q:2,c:425000,b:875}];const s=L.reduce((a,l)=>a+l.q*l.c,0);const t=L.reduce((a,l)=>a+Math.round(l.q*l.c*(l.b/10000)),0);console.log(s,t,s+t)'` prints `1000000 74375 1074375`. This mirrors `CalculateTotals` at [L93-L98](../server/Program.cs#L93-L98) (no midpoint occurs here, so JS and C# rounding agree).

2. **Per-line vs per-invoice rounding.** Goal: show the two twins can disagree. Three taxable lines of 100 cents at 875 bps.
   **Check:** `node -e 'console.log([100,100,100].reduce((a,c)=>a+Math.round(c*875/10000),0), Math.round(300*875/10000))'` prints `27 26`. The first number is this twin's strategy, the second is the TS twin's. Write down which one your tax authority would want and why it must be a documented rule.

3. **Forge a payment link.** Goal: show the token is not a secret.
   **Check:** `node -e 'console.log(Buffer.from("inv-1001").toString("base64"))'` prints `aW52LTEwMDE=`, the same bytes `Convert.ToBase64String(Encoding.UTF8.GetBytes(...))` produces at [L100](../server/Program.cs#L100).

4. **Find statuses nothing reaches.** Goal: list enum values that no endpoint assigns.
   **Check:** `grep -n "InvoiceStatus\.\(Overdue\|Void\)" server/Program.cs` shows only line 63 (`Void` in a guard); no line assigns `Overdue` or `Void`.

5. **Write the transition table this file implies.** Goal: turn the inline checks at [L52](../server/Program.cs#L52) and [L63](../server/Program.cs#L63) into an explicit table, then spot the `Paid -> Paid` and `Overdue -> Paid` rows.
   **Check:** `grep -n "Results.Conflict" server/Program.cs` prints exactly 2 lines (52 and 63); every legal transition must come from one of them.

6. **Trace the recurring run.** Goal: predict the invoice created by `POST /api/recurring/run` on a date after 2026-08-01.
   **Check:** from [L71-L78](../server/Program.cs#L71-L78): one `Draft` invoice for `cl-2`, a single 275000-cent line with 0 bps tax, due today + 14 days, and the template's `NextRunOn` becomes 2026-09-01.

## Interview Prompts

- Why are floats dangerous for invoice totals, and why does this file use `decimal` for the rate?
- Should tax be rounded per line or per invoice? Who decides?
- How would you prevent duplicate recurring invoices if `/api/recurring/run` is called twice at once?
- What should happen if email delivery fails after an invoice is marked sent?
- How would you replace the in-memory lists with EF Core without changing the endpoint contracts?

## Production Checklist (not implemented here)

- Audit every status transition.
- Signed, revocable payment links.
- Email through an outbox.
- Server-side PDF from an immutable snapshot taken at send time.
- Idempotent recurring generation per template and billing period.
