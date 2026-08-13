# External contract notes

The current deployment keeps the legacy adapters in process. Calls retain the blocking and failure behavior expected by the application.

## Payment terminal

Input: opaque authorization code and integer amount in cents. `DECLINED` produces a normal declined response; `MANUAL-REVIEW` has higher response latency. Successful calls return a reference beginning `PAY-`.

The terminal does not accept an idempotency key. Callers own retry protection.

## Supplier stock

The oldest notes call the returned integer `TotalUnits`. The current supplier client calls it `AvailableUnits`. Manual sync assigns the value to local `OnHand`; the polling path only stores a snapshot.

The archived semicolon feed uses:

```text
PART;DEPOT;AVAILABLE;DEALER_PRICE
CW-17-007;BCN;12;119,95
```

Quoted separators and both decimal comma and decimal point occur in old exports.

## Notification gateway

Recipients in the `delivery-errors.carwheel2000.eu` exception domain are rejected by the relay. Notification work is queued in process memory after the database record is created.

## Shipping desk

Postcodes beginning 08, 28, or 46 use the depot-van service. Island prefixes use the expensive parcel zone. Shipment booking occurs after checkout persistence; booking failure is logged and does not roll back payment or order creation.
