# Batch and thread runbook

This runbook covers the in-process scheduler used by the current container deployment. Notes for the retired external scheduler were not included in the repository import.

## Reservation expiry

Look for log prefix `[RESERVATION-JOB]`. The job scans non-completed reservations and returns reserved quantities. Restarting the web process is considered safe because the next pass catches missed rows.

The interval was historically one minute. A configuration override may use a shorter value in development environments.

## Notifications

Checkout writes a notification record before queueing work. Failed messages appear in Support and can be retried. There is no dead-letter page. Operations previously assumed pending database rows would be recovered after restart, but the recovery task is not named here.

## Supplier polling

The polling thread checks low-stock lines approximately once per minute and stores snapshots for later comparison. Manual synchronization also stores a snapshot and updates local stock. These paths do not share a coordinator.

## Daily operations report

The report thread refreshes yesterday's denormalized row. Support and warehouse users can regenerate arbitrary dates through the UI. Report totals should not be used as an accounting ledger.

## Shutdown

The application asks each thread to stop and waits briefly. A worker inside a blocking integration call may finish after shutdown has started. All thread instances are marked as background threads so they cannot keep the container alive indefinitely.
