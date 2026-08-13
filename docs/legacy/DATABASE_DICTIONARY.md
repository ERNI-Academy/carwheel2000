# Database field dictionary (partial)

This list combines notes from multiple releases and must be checked against schema creation in the application.

| Area | Field | Historical meaning |
|---|---|---|
| Stock | `OnHand` | Physical units according to the last local or supplier write |
| Stock | `Reserved` | Units held by reservations; older documents call this Committed |
| Reservation | `Status` | Free-text lifecycle code |
| Reservation | `ExpiresUtc` | ISO timestamp, normally UTC |
| Order | `Status` | Commercial lifecycle; some workers also store operational errors here |
| Order | `NotificationStatus` | Last known notification state, duplicated from Notifications |
| Quote | `TotalCents` | Delivered quote including discount, tax, and shipping |
| PaymentAttempt | `AmountCents` | Amount requested from the payment terminal |
| SupplierSnapshot | `AvailableUnits` | Supplier-provided availability; not necessarily physical total |
| StockMovement | `Quantity` | Usually a delta, except `SUPPLIER_SET`, where it is an absolute observed value |
| DailyReport | `Payload` | Pipe-delimited compatibility payload retained for an old export |

There is no migration table. Startup repeatedly executes `CREATE TABLE IF NOT EXISTS` and then conditionally seeds supplemental tables based on the presence of customer vehicles.
