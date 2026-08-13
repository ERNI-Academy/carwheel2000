# Customer and operations reports

These reports were copied from the support queue on 6 August 2026. Ticket text reflects what the reporter knew when the case was opened and may not describe the underlying system behavior accurately.

## CW-1842 — Customer charged twice after checkout appeared stuck

**Reporter:** Alice Driver · **Priority:** High  
**Observed:** The payment page took several seconds. Alice opened the same checkout in another tab and pressed Pay again. Two order references appeared and both show a paid transaction.  
**Expected:** One reservation can create at most one paid order. Retrying should return the existing result.  
**Evidence:** Both audit entries mention the same reservation ID; payment references differ. No gateway error was logged.

## CW-1847 — Reserved count changed after a cancelled reservation had disappeared

**Reporter:** Barcelona warehouse · **Priority:** High  
**Observed:** Two reservations were made for the same SKU. One was cancelled normally. Roughly two minutes later, the reserved count dropped again even though the second reservation was still active.  
**Expected:** Cancelling or expiring a reservation releases its quantity exactly once.  
**Evidence:** The application log later contains `[RESERVATION-JOB] expired ...` for the cancelled reservation.

## CW-1851 — Catalog disagrees with warehouse adjustment

**Reporter:** Wendy Warehouse · **Priority:** Medium  
**Observed:** A manual stock adjustment succeeds. The warehouse table and `/api/stock/{sku}` show the new count, but the customer catalog continues showing the old network availability for a while.  
**Expected:** Successful adjustments are visible consistently.  
**Evidence:** Refreshing the catalog repeatedly eventually changes the number without another adjustment.

## CW-1854 — Supplier sync leaves fewer units than supplier reported

**Reporter:** Barcelona warehouse · **Priority:** Medium  
**Observed:** Supplier sync for a SKU with reserved units reports, for example, “12 available units,” while the warehouse page immediately shows only 10 available.  
**Expected:** “Available” should have the same meaning in the supplier response and the local stock display.  
**Evidence:** The discrepancy equals the local reserved quantity. `CW-17-007` in Barcelona is a useful current record.

## CW-1859 — Paid order is “Processing” and retry does not repair it

**Reporter:** Sam Support · **Priority:** Medium  
**Observed:** Order `ORD-50005` has a paid payment attempt. The customer-facing order calls it Processing, while support shows raw order status `EMAIL_ERROR`. Retrying the notification fails again.  
**Expected:** Delivery of an email should not redefine the commercial order state, and support should see why retry cannot succeed.  
**Evidence:** Notification recipient is `case5@delivery-errors.carwheel2000.eu`; the payment reference is `PAY-CASE-5`.
