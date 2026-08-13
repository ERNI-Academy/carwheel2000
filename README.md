# CarWheel 2000

CarWheel 2000 is the company wheel-commerce and operations platform used by customers, support, and warehouse teams.

## Run it locally

The only prerequisite is Docker with Compose:

```bash
docker compose up --build
```

Open <http://localhost:8080>. The first start prepares the local application data.

If port 8080 is already occupied, choose another host port without editing Compose:

```bash
CARWHEEL_PORT=18080 docker compose up --build
```

Then open <http://localhost:18080>.

Local access accounts:

| Role | Username | Password |
|---|---|---|
| Customer | `alice` | `wheel123` |
| Support | `support` | `support123` |
| Warehouse | `warehouse` | `stock123` |

Stop the application with `docker compose down`. To reset the local data:

```bash
docker compose down -v
docker compose up --build
```

Deleting the volume permanently removes the local application data.

## Validate it

Run all tests in the SDK container, without installing .NET locally:

```bash
docker build --target test -t carwheel-2000-tests .
```

For a basic smoke check, log in as Alice, browse `/catalog`, save a delivered quote, reserve four wheels, open `/reservations`, and complete checkout. Operational JSON health is available at `/health`.

New customers can create an account at `/account/register`.

Additional operational information is available under `docs/legacy`. Some documents cover older releases and should be checked against current application behavior before being used for operational decisions.
