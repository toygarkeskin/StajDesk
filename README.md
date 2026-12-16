<div align="center">

**English** · [Türkçe](README.tr.md)

<img src="frontend/public/favicon.svg" alt="StajDesk logo" width="72" height="72">

# StajDesk

**Employee portal and service desk for a retail company.**

Support tickets · inventory · multi-step approvals · 43 department apps · internal communication — one portal, scoped by role.

[![CI](https://github.com/toygarkeskin/StajDesk/actions/workflows/ci.yml/badge.svg)](https://github.com/toygarkeskin/StajDesk/actions/workflows/ci.yml)
[![Release](https://img.shields.io/github/v/release/toygarkeskin/StajDesk)](https://github.com/toygarkeskin/StajDesk/releases)
[![Status: demo](https://img.shields.io/badge/status-demo-yellow.svg)](docs/roadmap.md)
[![Platform: Docker](https://img.shields.io/badge/platform-Docker%20Compose-2496ED.svg)](#installing)

[What works today](#what-works-today) · [Installing](#installing) · [Architecture](#architecture-at-a-glance) · [Documentation](#documentation) · [Contributing](#contributing)

</div>

---

<p align="center">
  <img src="docs/images/dashboard.png" alt="Employee home page: leave balance, open tickets, pending approvals, recent tickets, events and birthdays" width="100%">
</p>

The user interface and the detailed documentation under [`docs/`](docs/README.md) are in Turkish, because the
product is built for Turkish-speaking staff.

> **Project status: a working demo.** Tickets, approvals, inventory and internal communication run end to end
> and are covered by tests. It is **not ready for real users yet**: an empty production database is still filled
> with demo accounts, and restoring from a backup has not been rehearsed. [What works today](#what-works-today)
> is the honest table; the [roadmap](docs/roadmap.md) is where the rest sits.

## What is StajDesk?

StajDesk gathers the daily work of head-office, regional and store employees in one place. An employee reports a
fault, requests leave, submits daily store revenue or swaps a shift; the request is routed to the right team,
waits with whoever has to approve it, and the result arrives by e-mail and live on screen.

It is built around three commitments:

1. **Rules live on the server.** The UI only displays; permissions, visibility, leave balance, revenue
   consistency and shift conflicts are enforced by the API.
2. **Events are not dropped.** Notifications are written to an outbox in the same transaction as the change,
   then delivered through RabbitMQ to a worker. Events produced while the queue or worker is down are delivered later.
3. **No secrets in the repository.** The system refuses to start with missing or placeholder values.

## Screenshots

<table>
  <tr>
    <td width="50%"><img src="docs/images/login.png" alt="Sign-in screen"></td>
    <td width="50%"><img src="docs/images/tickets.png" alt="Ticket queue"></td>
  </tr>
  <tr>
    <td align="center">Sign-in: password plus e-mail code, or a passkey</td>
    <td align="center">Ticket queue with priority, status and SLA</td>
  </tr>
  <tr>
    <td width="50%"><img src="docs/images/ticket-detail.png" alt="Ticket detail"></td>
    <td width="50%"><img src="docs/images/submission.png" alt="Approval chain of a leave request"></td>
  </tr>
  <tr>
    <td align="center">Ticket detail: history, internal notes, files</td>
    <td align="center">Approval chain: who it is waiting for</td>
  </tr>
  <tr>
    <td width="50%"><img src="docs/images/leave.png" alt="Leave screen"></td>
    <td width="50%"><img src="docs/images/form-builder.png" alt="Form builder"></td>
  </tr>
  <tr>
    <td align="center">Leave: balance and working-day calculation</td>
    <td align="center">A new app without writing code</td>
  </tr>
  <tr>
    <td width="50%"><img src="docs/images/reports.png" alt="Reports"></td>
    <td width="50%"><img src="docs/images/system.png" alt="System health"></td>
  </tr>
  <tr>
    <td align="center">Reports</td>
    <td align="center">System health</td>
  </tr>
</table>

Screenshots are taken from the running application with demo data by
[`readme.shots.ts`](frontend/e2e/screenshots/readme.shots.ts) (`npm run screenshots`).

## Platform support

| | |
|---|---|
| Server | Any machine that runs Docker with Compose v2; images are built on Linux |
| Browser | Tested with Chromium (Playwright); layouts checked from 375 px to 2560 px |
| Phone | Works in the mobile browser ([guide](docs/guides/phone.md)); no native app |

<p align="center">
  <img src="docs/images/mobile.png" alt="The portal on a phone-width screen" width="260">
</p>

## Installing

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

## What works today

| Area | Works now | Not built yet |
|---|---|---|
| [Support tickets](docs/features/helpdesk.md) | SLA, assignment, routing rules, attachments, knowledge base, CSV | Inbound e-mail to ticket |
| [Forms and approvals](docs/features/workflows.md) | Form designer, approval chains, leave, expense, store revenue, shifts | Own logic for 38 of the 43 department apps |
| [Inventory](docs/features/inventory.md) | Hardware, licences, assignment history, warranty | — |
| [Communication](docs/features/communication.md) | Announcements, events, surveys, end-to-end encrypted messages | Group conversations |
| Accounts | HR request → IT approval, temporary password by e-mail, e-mail code, passkeys | LDAP / Entra ID |
| Storage | Files in a Docker volume, three encrypted personal fields | Object storage, encryption of files at rest |
| Operations | Health checks, structured logs, outbox | Multiple API instances (the outbox has no row locking) |

## Architecture at a glance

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
docs/            features, architecture, development, API, security, guides
```

## Why these technologies?

- **ASP.NET Core 10 and EF Core** keep every rule on the server, in typed code with migrations.
- **PostgreSQL** is the single source of truth; **Redis** only caches and rate-limits, so losing it loses no data.
- **RabbitMQ with an outbox** means a queue or worker outage delays notifications instead of dropping them.
- **React, TypeScript and TanStack Query** keep the UI a thin client of the API.
- **Docker Compose** brings the whole system up with one command.

The reasoning behind the bigger choices is recorded in the [decision records](docs/architecture/decisions/README.md).

## Documentation

| Where | What |
|---|---|
| [docs/README.md](docs/README.md) | Map of all documentation and where to start |
| [docs/development/](docs/development/getting-started.md) | Setup, project structure, standards, testing, releases |
| [docs/features/](docs/features/) | What each area does |
| [docs/architecture/](docs/architecture/overview.md) | Components, data model, decisions |
| [docs/api/](docs/api/README.md) | Endpoints and permissions |
| [docs/security/](docs/security/review.md) | Threat model, review, incident response |
| [docs/guides/](docs/guides/demo.md) | Demo, configuration, deployment, backup, troubleshooting |

## Building from source

You need **Docker**, **Node.js 22+** and the **.NET 10 SDK**; see [getting started](docs/development/getting-started.md).

```bash
node scripts/setup-secrets.mjs
docker compose up -d postgres redis rabbitmq seq mailpit
cd backend && dotnet run --project src/StajDesk.Api --launch-profile http   # http://localhost:5100
cd backend && dotnet run --project src/StajDesk.Worker
cd frontend && npm install && npm run dev                                   # http://localhost:5173
```

### Checks

```bash
cd backend && dotnet test        # 227 xUnit tests
cd frontend && npm test          # 114 Vitest tests
cd frontend && npm run e2e       # 47 Playwright tests against the running system
node scripts/check-docs.mjs      # relative links in Markdown files
```

CI builds with warnings as errors and runs unit and end-to-end tests, lint, secret scanning, documentation link
checks, dependency review and CodeQL.

## Contributing

See [CONTRIBUTING.md](CONTRIBUTING.md), [CODE_OF_CONDUCT.md](CODE_OF_CONDUCT.md) and [CHANGELOG.md](CHANGELOG.md).
Report vulnerabilities privately as described in [SECURITY.md](SECURITY.md).

## Licence

No licence has been chosen yet, so all rights are reserved by the author.

## Author

**Toygar Keskin** · internship project at Devoplus
