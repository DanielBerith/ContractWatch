# ContractWatch (backend)

Keeps a register of contracts and does the date work: notice deadlines, automatic renewal or
expiry on the right day, and a list of contracts that need a decision soon.

.NET 10 minimal API · EF Core 10 + SQLite · clean architecture · xUnit v3.

## Run it

```bash
dotnet tool restore                      # installs dotnet-ef (local tool, pinned in dotnet-tools.json)
dotnet build
dotnet test                              # unit + integration tests
dotnet run --project src/ContractWatch.Api
```

The API listens on http://localhost:5180. In Development it applies migrations on startup, seeds
demo data into an empty database (`src/ContractWatch.Api/contractwatch.db`), runs the lifecycle job
once, and serves the OpenAPI document at `/openapi/v1.json`. Sample requests are in
`src/ContractWatch.Api/ContractWatch.Api.http`. Delete the `.db` file to reseed.

Database migrations:

```bash
dotnet ef migrations add <Name> --project src/ContractWatch.Infrastructure --startup-project src/ContractWatch.Api --output-dir Persistence/Migrations
dotnet ef database update --project src/ContractWatch.Infrastructure --startup-project src/ContractWatch.Api
```

## Endpoints

| Method | Route | Purpose |
|---|---|---|
| GET/POST | `/api/counterparties` | List (search, paging) / create |
| GET/PUT | `/api/counterparties/{id}` | Get / edit |
| GET/POST | `/api/contracts` | List (status, counterpartyId, ownerEmail, autoRenew, endDateFrom/To, search, sortBy, descending, paging) / create as Draft |
| GET/PUT | `/api/contracts/{id}` | Get (with renewal history) / edit (Draft or Active) |
| POST | `/api/contracts/{id}/activate` | Draft → Active |
| POST | `/api/contracts/{id}/notice` | Record notice (Active only, on or before the deadline) |
| POST | `/api/contracts/{id}/terminate` | Active → Terminated, reason required |
| GET | `/api/contracts/upcoming-notice-deadlines?withinDays=30` | Active contracts with a notice deadline in the next N days |
| GET | `/api/contracts/{id}/audit-log` | Every change, with actor and old/new values |

Errors are RFC 9457 problem details: 400 invalid request (all field errors at once), 404 not found,
409 invalid status transition / duplicate / concurrent edit, 422 business rule violated. Each has a
stable `code`.

## Date rules

* **Dates are calendar dates (`DateOnly`) and the end date is inclusive.** A contract ending
  2026-12-31 is in force all that day; the job acts on it from 2027-01-01.
* **"Today"** comes from `TimeProvider`, converted to `ContractWatch:BusinessTimeZone` (default UTC).
* **Notice deadline** = end date − notice period days: the last day notice can be given. It is
  stored on the contract and recalculated whenever the term changes.
* **Renewal** extends the contract by the renewal length. Terms keep the anniversary day of the
  original end date instead of chaining `AddMonths`, so month ends do not drift:
  Jan 31 → Feb 28 → Mar 31, and Feb 28 2027 + 12 months → Feb 29 2028.
* **Catch-up:** after downtime, a contract that missed several terms is renewed once per term,
  each with its own history entry, audit entry and event.

## Lifecycle

```
Draft ──activate──▶ Active ──end date passed, auto-renew, no notice──▶ Active (renewed)
                      │──end date passed, otherwise──────────────────▶ Expired
                      └──terminate (reason)──────────────────────────▶ Terminated
```

The transition table lives in `ContractLifecycle`; anything else is rejected with 409.
Give-notice keeps the contract Active and changes what happens at the end of the term.

## Daily job

`DailyLifecycleJob` runs at startup and then daily at `ContractWatch:LifecycleJob:DailyRunTime`
(business time zone). The logic is in `ContractLifecycleProcessor` (Application) and is
idempotent. It:

1. renews or expires every Active contract past its end date (one save per term; a failing
   contract is logged and retried next run without blocking the others);
2. marks contracts that have entered their **notice window**: Active, no notice, and the deadline
   within `ContractWatch:NoticeWindowLeadDays` (default 30). This fires once per term.

## Extension points (for the planned features)

* **Domain events**: `ContractEnteredNoticeWindow`, `ContractRenewed` and `ContractExpired` are
  dispatched after commit to every registered `IDomainEventHandler<T>`. Notifications plug in as
  handlers. Today a logging handler is registered. For guaranteed delivery, swap the in-process
  dispatcher for an outbox.
* **Audit**: `AuditingSaveChangesInterceptor` audits every saved change to any `IAuditable`
  aggregate from the EF change tracker, so new features are audited automatically.
* **Users & roles**: the audit actor comes from `ICurrentActor` (the authenticated user name once
  auth exists; `anonymous` until then, `system` for background work). The contract owner is a
  name and email for now, which is what notifications need.
* **Obligations, milestones, escalations, documents**: add them as child entities of the
  `Contract` aggregate (like `RenewalHistoryEntry`) or as their own aggregates that reference
  `ContractId`.
* **Multi-tenancy**: entities have no static or global state; a `TenantId` plus EF global query
  filters fit the current model.

## Known limits (v1)

* SQLite stores decimals as text, so the contract value is not sortable or filterable in SQL.
  That's fine on SQL Server or PostgreSQL.
* With several API instances, each runs the job. Optimistic concurrency prevents double
  processing, but a distributed lock would avoid the wasted work.
* No authentication yet (deliberately out of scope).

## License

MIT. See [LICENSE](LICENSE). Demo and test data use placeholder names and reserved
`example.com` / `.example` addresses only.
