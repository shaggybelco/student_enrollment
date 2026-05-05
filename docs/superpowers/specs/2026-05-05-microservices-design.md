# StudentApp Microservices — Design

**Date:** 2026-05-05
**Author:** Charles
**Goal:** Re-implement the existing StudentApp monolith as a learning-oriented microservices system that exercises the genuinely interesting distributed-systems tradeoffs (per-service data ownership, async eventing, eventual consistency, idempotent consumers, JWKS-based auth).

This is a **learning project**, not a production migration. Decisions favor "feel the lesson" over "minimum operational cost."

---

## 1. Scope

### In scope
- Greenfield rewrite into four services + an API gateway, plus RabbitMQ and per-service SQL Server, all orchestrated by Docker Compose.
- Async eventing for cross-service data via RabbitMQ topic exchanges.
- Local read-only replicas in Enrollments populated from events (validation cache).
- RS256 JWT auth, with Auth service publishing a JWKS endpoint and other services fetching/caching the public key.
- Three-layer testing strategy (unit, integration with Testcontainers, end-to-end against full Compose stack).

### Out of scope
- Strangler-fig migration of the existing monolith. The existing `StudentApp` project remains untouched as a reference.
- Migrating data from the existing `Studentapp.db`. New services start with empty databases.
- Production concerns: secrets manager, TLS termination, observability stack (metrics/tracing), horizontal scaling, blue/green deploys.
- Contract tests (Pact), chaos tests, load tests.
- Kubernetes. Docker Compose only.
- Outbox pattern at day one (intentionally deferred — see Section 5.2).

---

## 2. Architecture

```
                        ┌────────────────────┐
   Client (Postman) ───▶│  API Gateway (YARP)│  :8080
                        └────────┬───────────┘
                                 │ HTTP (JWT in Authorization header)
        ┌────────────────────────┼────────────────────────┐
        ▼                ▼                ▼                ▼
   ┌─────────┐     ┌──────────┐    ┌──────────┐    ┌──────────────┐
   │  Auth   │     │ Students │    │ Courses  │    │ Enrollments  │
   │ :5001   │     │  :5002   │    │  :5003   │    │    :5004     │
   └────┬────┘     └────┬─────┘    └────┬─────┘    └──────┬───────┘
        │               │               │                  │
        ▼               ▼               ▼                  ▼
     auth_db      students_db      courses_db        enrollments_db
                       │               │                  ▲
                       │               │                  │ (subscribes)
                       └───────┬───────┘                  │
                               ▼                          │
                       ┌────────────────┐                 │
                       │   RabbitMQ     │─────────────────┘
                       │  :5672 / :15672│
                       └────────────────┘
```

### Components

| Component | Purpose | Port |
|---|---|---|
| API Gateway (YARP) | Routes external HTTP traffic to services. No auth logic. | 8080 |
| Auth service | Owns `AppUser`. Login, register, JWKS. Signs RS256 JWTs. | 5001 |
| Students service | CRUD on `Student`. Publishes `student.*` events. | 5002 |
| Courses service | CRUD on `Course`. Publishes `course.*` events. | 5003 |
| Enrollments service | CRUD on `Enrollment`. Subscribes to `student.*` and `course.*`. | 5004 |
| RabbitMQ | Topic-based event bus. | 5672 / 15672 |
| Per-service SQL Server | One container per service: `auth-db`, `students-db`, `courses-db`, `enrollments-db`. | (internal) |

Services communicate **only** via:
- HTTP through the gateway (client → service)
- RabbitMQ events (service → service, async)
- The Auth JWKS endpoint (Auth → other services on startup)

No service ever queries another service's database. No service makes synchronous service-to-service HTTP calls during request handling. The only sync HTTP cross-service call is the JWKS fetch at startup.

---

## 3. Service designs

### 3.1 Auth (port 5001)

- **Owns:** `AppUser (Id, Email, PasswordHash, Roles)`
- **Endpoints:**
  - `POST /register` — creates user
  - `POST /login` — verifies password, returns JWT
  - `GET /.well-known/jwks.json` — returns public key in JWK format, **unauthenticated**
- **DB:** `auth_db`, single `AppUsers` table
- **Keys:** RS256 keypair; private key mounted from `./keys/private.pem` into the Auth container only.
- **JWT claims:** `sub` (user id), `email`, `roles`, `iss=auth`, `aud=studentapp`, `exp` = now + 60 min
- **Publishes:** nothing (could publish `UserRegistered` later; not required for this design)

### 3.2 Students (port 5002)

- **Owns:** `Student (Id, Name, Email, DateOfBirth, ...)` (preserve fields from existing monolith)
- **Endpoints:** standard CRUD on `/students`, all `[Authorize]`
- **DB:** `students_db`
- **Publishes** to exchange `student.events` (topic):
  - `student.created` on create
  - `student.updated` on update
  - `student.deleted` on delete

### 3.3 Courses (port 5003)

Mirror of Students, for `Course (Id, Title, Code, Credits, ...)`. Publishes `course.created` / `course.updated` / `course.deleted` to exchange `course.events`.

### 3.4 Enrollments (port 5004)

- **Owns:** `Enrollment (Id, StudentId, CourseId, EnrolledAt, Grade)`
- **Owns local replicas:**
  - `StudentRefs (Id, Name)` — read-only, populated from `student.*` events
  - `CourseRefs (Id, Title)` — read-only, populated from `course.*` events
  - `ProcessedEvents (EventId, ProcessedAt)` — idempotency log
- **Endpoints:**
  - `POST /enrollments` — validates `StudentId` and `CourseId` against local refs, then inserts
  - `GET /enrollments`
  - `GET /enrollments/student/{id}`
  - `DELETE /enrollments/{id}`
- **Validation on enroll:** local DB lookup against `StudentRefs` / `CourseRefs`. No HTTP calls.
- **Subscribes to:** `student.events` and `course.events` (see Section 5.3).

### 3.5 API Gateway (port 8080, YARP)

Pure routing config in `appsettings.json`:

| Path prefix | Forwards to |
|---|---|
| `/auth/*` | `http://auth:5001` |
| `/students/*` | `http://students:5002` |
| `/courses/*` | `http://courses:5003` |
| `/enrollments/*` | `http://enrollments:5004` |

No JWT validation, no rate limiting, no transformation.

---

## 4. Authentication

### 4.1 Key strategy

- RS256 (asymmetric). Auth holds the private key; everyone else holds the public key.
- For dev: a `keys/` folder at the repo root contains `private.pem` and `public.pem`, generated once with `openssl`. Only the Auth container mounts it (`/keys:ro`).
- Other services do **not** read keys from disk. They fetch via JWKS.

### 4.2 JWKS endpoint

Auth exposes `GET /.well-known/jwks.json` returning the public key in JWK format. ASP.NET Core has no built-in JWKS publisher; the implementation loads the PEM and converts to `Microsoft.IdentityModel.Tokens.JsonWebKey` (~30 lines).

### 4.3 Public key bootstrapping (Students / Courses / Enrollments)

On startup, each service:

1. Calls `GET http://auth:5001/.well-known/jwks.json` (with retry).
2. Configures `JwtBearerOptions.TokenValidationParameters.IssuerSigningKey` from the response.
3. Caches the key in memory; refreshes on a timer (every 60 minutes) so future key rotation works.

If the JWKS fetch fails after retries, the service **fails to start**. (Hard dependency. `docker-compose depends_on: [auth]` handles startup order.)

### 4.4 Login flow

```
Client → Gateway → Auth: POST /login {email, password}
Auth → auth_db: verify password hash
Auth: sign JWT with RS256 private key
Auth → Gateway → Client: 200 { token }
```

### 4.5 Authenticated request flow

```
Client → Gateway → Students: GET /students  Authorization: Bearer <token>
Students: validate JWT signature using cached public key
Students: validate iss=auth, aud=studentapp, exp
Students → Gateway → Client: 200 [...]
```

---

## 5. Eventing

### 5.1 Event envelope

Every published event uses the same envelope:

```json
{
  "eventId": "guid",
  "eventType": "student.created",
  "occurredAt": "2026-05-05T10:00:00Z",
  "version": 1,
  "payload": { "id": 42, "name": "Jane Doe", "email": "..." }
}
```

- `eventId` — unique per publish, used by consumers for deduplication.
- `version` — schema version, lets payload shape evolve.

### 5.2 Publish path & outbox decision

For day one, publish runs **after** `EF SaveChanges` succeeds, in the same request handler, before returning the response. No outbox table.

**Known flaw:** if the service crashes between `SaveChanges` and `Publish`, the entity exists but the event is lost. Enrollments will never learn about the new student.

This is **intentional** for the learning arc:

1. Build it without an outbox.
2. Reproduce the bug deliberately (kill the container mid-request via integration test or manual `docker kill`).
3. Add the **transactional outbox pattern** as a clearly-motivated follow-up: write the event to an `OutboxMessages` table inside the same EF transaction as the entity insert, drain it with a background `IHostedService` that publishes to RabbitMQ and marks rows as sent.

The design **does not** include the outbox in v1. It is called out here so future iterations can add it without re-deriving the motivation.

### 5.3 RabbitMQ topology

- **Exchanges (durable, topic):**
  - `student.events` — published by Students
  - `course.events` — published by Courses
- **Queues (durable, in Enrollments):**
  - `enrollments.student-events` bound to `student.events` with routing key `student.*`
  - `enrollments.course-events` bound to `course.events` with routing key `course.*`
- **Messages:** persistent (`delivery-mode: 2`).
- **Dead-letter:** each consumer queue has a DLX (`enrollments.dlq.student`, `enrollments.dlq.course`); messages are dead-lettered after N redelivery attempts (default N=5).

### 5.4 Consume path (Enrollments)

For each message:

1. Open EF transaction.
2. Lookup `eventId` in `ProcessedEvents`. If present → ack and return (idempotent skip).
3. Apply payload according to event type (table below).
4. Insert into `ProcessedEvents (eventId, processedAt)`.
5. Commit transaction.
6. Ack message.

If step 3–5 throws:
- Transient errors (DB connection, deadlock) → nack with requeue.
- Persistent errors after N attempts → message goes to DLQ.

**Event handlers:**

| Event type | Action |
|---|---|
| `student.created` | Upsert `StudentRefs (Id, Name)`. (Upsert, not insert, so a re-delivered event after a missed dedup is still safe.) |
| `student.updated` | Update `StudentRefs.Name` for the matching `Id`. If row missing, insert. |
| `student.deleted` | Delete `StudentRefs` row. **Do not** cascade-delete `Enrollments`. Existing enrollment rows remain with the old `StudentId`; reads that join to `StudentRefs` return `StudentName = null`. |
| `course.created` / `.updated` / `.deleted` | Same semantics as student events, against `CourseRefs`. |

The "don't cascade delete enrollments" rule is deliberate: in a real system, deleting a Student usually means soft-delete or anonymization, not erasing transactional history. We keep enrollment rows for historical correctness.

**New enrollments after a delete:** because `POST /enrollments` validates against `StudentRefs` / `CourseRefs`, any attempt to enroll a deleted student or into a deleted course returns `404`. Existing enrollments are unaffected.

### 5.5 Ordering

RabbitMQ does not guarantee global ordering. Per-queue ordering is preserved as long as a single consumer thread services each queue. For v1, **one consumer thread per queue**. Multi-consumer concurrency is a separate lesson and explicitly deferred.

### 5.6 Eventual consistency edge case

A new `Student` is created → `student.created` is published → a request to enroll that student arrives at Enrollments **before** the event has been consumed → `StudentRefs` lookup misses → `404 Student not found`.

This is correct behavior for this design and accepted. It is observable in the E2E test suite (Section 7.3).

---

## 6. Repo layout

New sibling solution next to existing `StudentApp` (the existing project is **not** modified):

```
C:\Users\ShaggySambo\source\repos\
├── StudentApp\                       ← existing monolith, untouched (reference)
└── StudentApp.Microservices\         ← new
    ├── StudentApp.Microservices.slnx
    ├── docker-compose.yml
    ├── docker-compose.override.yml
    ├── keys\
    │   ├── private.pem
    │   └── public.pem
    ├── src\
    │   ├── Gateway\
    │   │   ├── Gateway.csproj
    │   │   ├── Program.cs
    │   │   ├── appsettings.json
    │   │   └── Dockerfile
    │   ├── Services\
    │   │   ├── Auth\
    │   │   │   ├── Auth.Api\
    │   │   │   └── Auth.Contracts\           (empty in v1)
    │   │   ├── Students\
    │   │   │   ├── Students.Api\
    │   │   │   └── Students.Contracts\       (StudentCreated/Updated/Deleted records)
    │   │   ├── Courses\
    │   │   │   ├── Courses.Api\
    │   │   │   └── Courses.Contracts\
    │   │   └── Enrollments\
    │   │       └── Enrollments.Api\          (refs Students.Contracts + Courses.Contracts)
    │   └── Shared\
    │       ├── Shared.Messaging\             (RabbitMQ wrapper, envelope, idempotency helpers)
    │       └── Shared.Auth\                  (JWKS fetch, common JWT setup)
    └── tests\
        ├── Services\
        │   ├── Auth.Tests\
        │   ├── Students.Tests\
        │   ├── Courses.Tests\
        │   └── Enrollments.Tests\
        └── E2E\
            └── E2E.Tests\
```

### Sharing rules

- `Shared.*` projects contain **infrastructure only** — RabbitMQ plumbing, JWKS bootstrap, generic envelope. No domain types.
- `*.Contracts` projects are the **only** way one service learns the shape of another's events. They contain DTO records and event-type constants. Other services reference the contracts project, never the API project.
- Domain types are never shared across services. Each service defines its own `Student`/`Course` entities (Enrollments has `StudentRef`/`CourseRef`, which are deliberately a subset).

### Each Api project structure

Mirrors the existing monolith's conventions where they make sense:

```
Auth.Api\
  Controllers\
  Data\         ← AppDbContext + EF config
  DTOs\
  Interfaces\
  Migrations\
  Models\
  Repositories\
  Services\
  Program.cs
  Dockerfile
```

---

## 7. Testing

### 7.1 Unit tests

- xUnit, EF Core `UseInMemoryDatabase` for repository tests.
- Mock `IPublisher` (the `Shared.Messaging` interface) to assert events would be published, without booting RabbitMQ.
- Live in `tests/Services/<Service>.Tests/`.

### 7.2 Integration tests

- **Testcontainers for .NET** (`Testcontainers.MsSql`, `Testcontainers.RabbitMq`) boot ephemeral SQL Server + RabbitMQ per test class.
- Use `WebApplicationFactory<Program>` to host the service in-process, hitting real HTTP, real DB, real broker.
- Asserts:
  - `POST /students` → row in `Students` table → `student.created` lands on a test queue bound to `student.events`.
  - Enrollments consumer: publish a `student.created` event → row appears in `StudentRefs`.
  - Idempotency: publish the same event twice → `StudentRefs` has one row, `ProcessedEvents` has one row.

### 7.3 End-to-end tests

- One project (`tests/E2E/E2E.Tests/`) brings up the full `docker-compose.yml` (Testcontainers `DockerComposeBuilder` or a manual fixture).
- Golden-path scenarios:
  1. Register → login → token returned and validated.
  2. Create student → poll Enrollments' `StudentRefs` until populated (proves event flow).
  3. Create course → enroll student → success.
  4. Try to enroll non-existent student → `404`.
  5. Enroll **immediately** after creating a student → may `404` once, succeeds on retry. Explicit test for the eventual-consistency lesson (Section 5.6).

### 7.4 Explicitly excluded from v1

- Contract tests (Pact).
- Load / chaos tests.
- Performance benchmarks.

---

## 8. Local dev experience

```
docker-compose up --build
```

Brings up: 4 SQL Server containers, 4 service containers, 1 gateway, 1 RabbitMQ.

- API entry point: `http://localhost:8080`
- RabbitMQ UI: `http://localhost:15672` (guest/guest)
- Each service runs its own EF migrations on startup via `db.Database.Migrate()` — no manual migration step.

### Key generation (one-time)

```
openssl genpkey -algorithm RSA -out keys/private.pem -pkeyopt rsa_keygen_bits:2048
openssl rsa -pubout -in keys/private.pem -out keys/public.pem
```

`keys/` is gitignored.

---

## 9. Decisions log (key choices made during brainstorming)

| Decision | Choice | Rejected alternative |
|---|---|---|
| Infra depth | Docker Compose + RabbitMQ | Code-only; Compose without broker; Kubernetes |
| Service split | 4 services (Auth, Students, Courses, Enrollments) | 3-service variants |
| DB per service | Yes — 4 separate SQL Server DBs | Shared DB; one DB with schemas |
| Cross-service data | Async events + local replicas in Enrollments | Sync HTTP validation |
| JWT validation | Each service validates with cached public key (RS256) | Gateway-only validation |
| Migration strategy | Greenfield, sibling solution | Strangler fig; in-place split |
| Outbox pattern | Deferred — start without, add later as a motivated follow-up | Build outbox in v1 |

---

## 10. Open questions deferred to implementation planning

These are not architectural choices — they are knobs the implementation plan will set:

- Concrete RabbitMQ client library (`RabbitMQ.Client` directly, vs. `MassTransit`, vs. `EasyNetQ`). Tradeoff is "more code, more learning" vs. "less code, less plumbing visible."
- DLQ retry count default and backoff strategy.
- JWT TTL (default 60 min in design — adjust during impl).
- SQL Server vs. SQL Server Express image for resource use on dev machine.
- Which of `WebApplication.CreateBuilder` extension methods get factored into `Shared.Auth` vs. duplicated per service.
