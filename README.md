<div align="center">

**English** · [Türkçe](README.tr.md)

<img src="frontend/public/favicon.svg" alt="StajDesk logo" width="72" height="72">

# StajDesk

**Employee portal and service desk for a retail company.**

Support tickets · inventory · multi-step approvals · 43 department apps · internal communication — one portal, scoped by role.

[![CI](https://github.com/toygarkeskin/StajDesk/actions/workflows/ci.yml/badge.svg)](https://github.com/toygarkeskin/StajDesk/actions/workflows/ci.yml)
[![Release](https://img.shields.io/github/v/release/toygarkeskin/StajDesk)](https://github.com/toygarkeskin/StajDesk/releases)

[Quick start](#quick-start) · [Screenshots](#screenshots) · [Features](#features) · [Architecture](#architecture) · [Troubleshooting](docs/guides/troubleshooting.md) · [Roadmap](docs/roadmap.md)

</div>

---

<p align="center">
  <img src="docs/images/dashboard.png" alt="Employee home page: leave balance, open tickets, pending approvals, recent tickets, events and birthdays" width="100%">
</p>

The user interface and the detailed documentation under [`docs/`](docs/README.md) are in Turkish, because the
product is built for Turkish-speaking staff.

## What it is

StajDesk gathers the daily work of head-office, regional and store employees in one place. An employee reports a
fault, requests leave, submits daily store revenue or swaps a shift; the request is routed to the right team,
waits with whoever has to approve it, and the result arrives by e-mail and live on screen.

It follows three rules:

1. **Rules live on the server.** The UI only displays; permissions, visibility, leave balance, revenue
   consistency and shift conflicts are enforced by the API.
2. **Events are not dropped.** Notifications are written to an outbox in the same transaction as the change,
   then delivered through RabbitMQ to a worker. Events produced while the queue or worker is down are delivered later.
3. **No secrets in the repository.** The system refuses to start with missing or placeholder values.

> **This is a demo environment.** Users, stores and regions are fictional. In development, e-mail never leaves
> your machine (Mailpit). Read [SECURITY.md](SECURITY.md) before running it anywhere else.

## Screenshots

| | |
|---|---|
| ![Ticket queue](docs/images/tickets.png) | ![Ticket detail](docs/images/ticket-detail.png) |
| ![Approval chain of a leave request](docs/images/submission.png) | ![Form builder](docs/images/form-builder.png) |
| ![Reports](docs/images/reports.png) | ![System health](docs/images/system.png) |

Screenshots are taken from the running application with demo data by
[`readme.shots.ts`](frontend/e2e/screenshots/readme.shots.ts) (`npm run screenshots`).

## Quick start

Requirements: **Docker** (Compose v2) and **Node.js 20+** (only to generate local secrets).

```bash
node scripts/setup-secrets.mjs   # writes .env with random passwords and a JWT key
docker compose up -d --build
```

The first start creates the schema and fills an empty database with demo data.

| What | Address |
|---|---|
| Portal | http://localhost:3100 |
| E-mails (Mailpit), **login codes arrive here** | http://localhost:8126 |
| API reference (Swagger) | http://localhost:3100/swagger |
| Logs (Seq) | http://localhost:5342 |
| Queues (RabbitMQ) | http://localhost:15673 |
| Health | http://localhost:3100/health/ready |

Only the portal is reachable from the network; infrastructure and admin UIs listen on this machine only.
For HTTPS in production see the [deployment guide](docs/guides/deployment.md) (Turkish).

### Demo accounts

The password is the `SEED_DEFAULT_PASSWORD` value in your `.env`. After the password, a 6-digit code is sent to
the account's address; read it in Mailpit.

| E-mail | Role |
|---|---|
| `calisan@devoplus.local` | Employee |
| `mudur@devoplus.local` | Department manager |
| `it.destek@devoplus.local` | IT support |
| `ik.uzman@devoplus.local` | Human resources |
| `superadmin@devoplus.local` | Super administrator |
| `ceo@devoplus.local` | CEO |
| `magaza.yonetici@devoplus.local` | Store manager |
| `yeni.personel@devoplus.local` | New hire (must set a password first) |

## Features

| Area | What works |
|---|---|
| Support tickets | Status workflow, priority-based SLA, group/person assignment, internal notes, attachments, history, list and board views, CSV export |
| Routing rules | By category, department, keyword and priority, with a dry-run tool |
| Knowledge base | Articles and FAQ, helpful votes |
| Inventory | Hardware and software licences, assignment history, warranty tracking |
| Forms and approvals | Form designer (12 field types); approver by manager, department manager, role, person, owning unit or a person picked in the form |
| Leave, expense, advance | Entitlement by seniority, working days and holidays, balance checks, configurable limits |
| Store revenue, shifts | Duplicate and consistency checks, 30-day dashboard; swap requires the other person's approval |
| Accounts | No public sign-up; HR requests, IT approves, temporary password, forced change; e-mail code or passkey |
| Encrypted messaging | End-to-end encrypted one-to-one messages ([limits](docs/guides/e2ee.md)) |
| Personal data | Phone, birth date and bio encrypted with AES-256-GCM |
| Notifications, reports | In-app, live (SignalR) and e-mail; ticket, workflow, inventory and HR reports |
| Public site | Manageable banners, public news and job postings, live exchange rates and weather |

### Known limitations

- 38 of the 43 department apps share the generic form and approval engine and have no logic of their own.
- No LDAP / Entra ID integration and no object storage; uploaded files live in a Docker volume.
- Uploaded files and data other than the three encrypted fields are not encrypted at rest.
- Run a single API instance: the outbox has no row locking.
- No software licence has been chosen yet.

See [open findings](docs/audit/INITIAL_FINDINGS.md) and the [roadmap](docs/roadmap.md).

## Architecture

```mermaid
flowchart LR
    B[Browser] -->|HTTPS| W[web · nginx<br/>React SPA]
    W -->|/api · /hubs| A[api · ASP.NET Core 10]
    A -->|EF Core| P[(PostgreSQL)]
    A -->|cache · rate limit| R[(Redis)]
    A -->|outbox| Q[[RabbitMQ]]
    Q --> K[worker · .NET]
    K -->|notification rows| P
    K -->|pub/sub| R
    R --> A
    A -->|SignalR| B
    K -->|SMTP| M[Mailpit / SMTP]
    A -. logs .-> S[Seq]
    K -. logs .-> S
```

Dependencies point inwards: `Domain` depends on nothing, `Infrastructure` only on `Domain`, `Api` and `Worker` are
outermost. [`ArchitectureTests`](backend/tests/StajDesk.Tests/ArchitectureTests.cs) fail if this is violated.

```text
backend/src/     StajDesk.Domain · StajDesk.Infrastructure · StajDesk.Api/Features/<Area> · StajDesk.Worker
backend/tests/   xUnit
frontend/src/    components · lib · store · pages
frontend/e2e/    Playwright
docs/            architecture, ADRs, API, guides, security, audit
```

Stack: ASP.NET Core 10, EF Core, PostgreSQL 17, Redis, RabbitMQ; React 19, TypeScript, Vite, Tailwind CSS 4,
TanStack Query, Zustand; Docker Compose and Caddy.

## Development and tests

```bash
node scripts/setup-secrets.mjs
docker compose up -d postgres redis rabbitmq seq mailpit
cd backend && dotnet run --project src/StajDesk.Api --launch-profile http   # http://localhost:5100
cd backend && dotnet run --project src/StajDesk.Worker
cd frontend && npm install && npm run dev                                   # http://localhost:5173
```

```bash
cd backend && dotnet test        # 227 xUnit tests
cd frontend && npm test          # 114 Vitest tests
cd frontend && npm run e2e       # 46 Playwright tests against the running system
node scripts/check-docs.mjs      # relative links in Markdown files
```

CI builds with warnings as errors and runs unit and end-to-end tests, lint, secret scanning, documentation link
checks, dependency review and CodeQL.

## Contributing and security

See [CONTRIBUTING.md](CONTRIBUTING.md) and [CHANGELOG.md](CHANGELOG.md). Report vulnerabilities privately as
described in [SECURITY.md](SECURITY.md).

## Author

**Toygar Keskin** · internship project at Devoplus
