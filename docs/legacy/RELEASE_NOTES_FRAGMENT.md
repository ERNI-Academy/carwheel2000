# Unsorted release-note fragments

## 18.7

- Added reservation expiry thread after the scheduled-task account expired.
- Cancellation now releases stock immediately.
- Completed reservations excluded from nightly cleanup.

## 19.4 (partial rollout)

- Added `StockManagerV2` and saleable-wheel service.
- New price engine behind feature switch.
- API consumers may continue using `/api/v1/availability` until dealer portal migration.

## 21.2

- Supplier renamed `TotalUnits` to `AvailableUnits`.
- Emergency importer change deployed during warehouse close.
- No regression test was attached to the change record.

## 23.1

- Support requested one combined timeline across order, payment, notification, shipment, and notes.
- Email delivery errors displayed as Processing in the customer portal to avoid showing technical text.

## 25.6

- Added return queue and customer garage from the abandoned account redesign.
- Daily report moved back into the web process for the container rollout.
