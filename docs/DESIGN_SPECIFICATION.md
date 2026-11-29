# Design Specification - Course Waitlist Slice (.NET 10 / C# 14)

**Scope:** enrolment, drop and FIFO waitlist promotion for **one** course offering.
**Out of scope (per assessment):** frontend, catalog, payments, identity, multi-term registration,
deployment, new database, configurable policy engine.
**Starter project:** none was supplied, so the permitted fallback is used - a small service with an
in-memory store plus a thin console adapter.
**Stack:** .NET 10 (LTS), C# 14, nullable reference types on, xUnit for tests. The only runtime package is
`Microsoft.Extensions.Logging.Abstractions`.

---

## 1. Assumptions and policy decisions

| # | Decision | Rationale |
|---|---|---|
| A1 | **Prerequisite rule:** a learner is eligible iff they completed **every** course code required by the offering (`required ⊆ completed`). No required courses means everyone is eligible. | Simplest unambiguous rule that still exercises the policy seam. Grades, co-requisites and expiry are out of scope. |
| A2 | **Ineligible at request time:** the learner is rejected (`Ineligible`) and is **not** enrolled and **not** waitlisted - even when the course is full. | Acceptance criterion 4; the waitlist therefore only admits eligible learners. |
| A3 | **Ineligible at the front of the queue (skip vs. retain):** the learner is **skipped and retained at their original position**. They are never enrolled while ineligible. If they later become eligible they keep their priority. | A learner's record can change while they wait. Silently removing them would destroy their place; retaining preserves FIFO fairness. Applied identically in every path (`CourseOffering.PromoteNext`). |
| A4 | Eligibility is evaluated **again** when a seat becomes available, against the learner's *current* record. A waiter whose record is missing counts as ineligible. | Prevents promotion on stale data. |
| A5 | **No vacant seat while an eligible learner waits.** Every command that can consume or free a seat first *reconciles* the waitlist (promotes eligible waiters in FIFO order). | Stops a new request overtaking an earlier waiter who regained eligibility after a seat opened. |
| A6 | Dropping a learner who is only **waitlisted** removes them from the waitlist (`LeftWaitlist`). Dropping someone who is neither enrolled nor waitlisted is a no-op (`NotEnrolled`). | Clear, idempotent result for repeated or invalid drops. |
| A7 | A learner who dropped may enrol again as a fresh request (back of the queue if full). | No special re-entry privileges. |
| A8 | Learner ids and course codes match `[A-Za-z0-9_-]{1,64}` (ASCII, case-sensitive). | Closed alphabet: no injection or log-forging vectors; trivial to validate. |
| A9 | Learners are looked up through `ILearnerRepository`; the service never creates learners. Unknown ids give `UnknownLearner`. | Identity is out of scope; the registry is an injected dependency. |

---

## 2. Architecture

```
src/CourseWaitlist.Cli          (adapter + composition root)   -> references CourseWaitlist
src/CourseWaitlist
    Application/   EnrollmentService, OperationResult, Outcome, OfferingSnapshot,
                   ILearnerRepository, IOfferingRepository           (use cases + ports)
    Domain/        CourseOffering (aggregate), LearnerId, CourseCode, Learner (value objects),
                   IEligibilityPolicy, PrerequisitePolicy, DomainExceptions
    Infrastructure/ InMemoryLearnerRepository, InMemoryOfferingRepository   (adapters)
tests/CourseWaitlist.Tests      (xUnit)
```

Dependencies point **inward**: `Cli -> Application -> Domain`. `Application` depends only on abstractions
(`I*Repository`, `IEligibilityPolicy`); `Infrastructure` implements the ports and is referenced only by the
composition root (`CliRunner.BuildContext`) and tests.

### 2.1 Pattern catalogue

| Pattern | Where | Why |
|---|---|---|
| **Layered / Clean (ports and adapters)** | folders + project split | Domain has no framework or I/O dependency; adapters are replaceable. |
| **Service Layer / Application Service** | `EnrollmentService` | Single transactional entry point; keeps adapters thin and rules out of them. |
| **Aggregate Root (DDD)** | `CourseOffering` | One consistency boundary owns the enrolled set and the waitlist, so invariants I1-I4 live in one place. |
| **Value Object** | `LearnerId`, `CourseCode`, `Learner`, `OperationResult`, `OfferingSnapshot` | Immutable, validated at construction (invalid ids are unrepresentable), safe across threads. Removes primitive obsession. |
| **Repository** | `ILearnerRepository`, `IOfferingRepository` + in-memory adapters | Persistence is a port; a database adapter drops in without touching the service. |
| **Strategy** | `IEligibilityPolicy` / `PrerequisitePolicy` | Eligibility is swappable without modifying the service (not a policy *engine*). |
| **Dependency Injection + Composition Root** | `EnrollmentService` constructor, `CliRunner.BuildContext` | Concrete classes are chosen in one place; `ILogger<T>` is injected (optional, defaults to `NullLogger`). |
| **Result object** | `OperationResult` + `Outcome` | Expected business conditions are values, not exceptions. |
| **Adapter** | `CourseWaitlist.Cli` | Translates text I/O to service calls; contains no rules. |
| **Pessimistic lock as transaction boundary** | `EnrollmentService._gate` (`System.Threading.Lock`) | Each command is atomic and serialised in this single-process slice (a lightweight stand-in for a Unit of Work). |
| **Defence in depth** | domain throws `DomainException` subclasses though the service pre-checks | The aggregate cannot be driven into an invalid state by a faulty caller. |
| **Structured, source-generated logging** | `[LoggerMessage] LogOutcome` | Allocation-free, template-based logging; only enum/constant values are logged. |

### 2.2 SOLID mapping

| Principle | Evidence |
|---|---|
| **S**ingle Responsibility | `CourseOffering` = seat/queue rules; `PrerequisitePolicy` = eligibility; `EnrollmentService` = validation + locking + orchestration; repositories = storage; `OperationResult` = output shape; `CliRunner` = I/O. |
| **O**pen/Closed | New eligibility rules are new `IEligibilityPolicy` implementations; new storage is a new repository implementation. `EnrollmentService` is untouched. |
| **L**iskov Substitution | Any `ILearnerRepository`/`IOfferingRepository`/`IEligibilityPolicy` can replace the shipped ones. Tests do exactly this: `ForgetfulLearnerRepository`, `ExplodingPolicy`, `YieldingPolicy`. |
| **I**nterface Segregation | Narrow ports: learner repo = `Find`/`Save`; offering repo = `GetOffering`/`Save`; policy = one method. |
| **D**ependency Inversion | `EnrollmentService` depends on interfaces only; wiring happens in the composition root and tests. |

### 2.3 Coding standards applied

Nullable reference types enabled everywhere; `ArgumentNullException.ThrowIfNull` / `ThrowIfLessThan` guard
clauses; immutable value objects (`record`, `FrozenSet`); file-scoped namespaces; collection expressions;
no mutable statics; no reflection, `dynamic`, `unsafe` or process/file/network APIs; sealed classes by
default; constant (non-interpolated) user-facing messages; invariant-culture formatting
(`string.Create(CultureInfo.InvariantCulture, ...)`); central package management and an SDK 10 baseline in
`global.json` with major-version roll-forward; `.editorconfig`; analysis level `latest-recommended`, with CI
building under `-warnaserror`.

---

## 3. Data and API design

### 3.1 Types

| Type | Shape |
|---|---|
| `LearnerId`, `CourseCode` | `sealed record`, private constructor, `TryCreate(string?, out T?)` / `Create(string?)`, value equality |
| `Learner` | `Id`, `CompletedCourses : IReadOnlySet<CourseCode>` (frozen copy) |
| `CourseOffering` | `CourseCode`, `Capacity >= 1`, private ordered `_enrolled` and `_waitlist` lists; snapshot-copy `Enrolled`/`Waitlist`; `Place`, `Drop`, `LeaveWaitlist`, `PromoteNext(Predicate<LearnerId>)` |
| `Outcome` | `Enrolled, Waitlisted, AlreadyEnrolled, AlreadyWaitlisted, Ineligible, UnknownLearner, InvalidRequest, Dropped, LeftWaitlist, NotEnrolled` |
| `OperationResult` | `Outcome`, `LearnerId?` (null for invalid input - never echoed), `Message` (constant), `WaitlistPosition`, `Promoted`, `IsSuccess` |
| `OfferingSnapshot` | `CourseCode, Capacity, SeatsAvailable, Enrolled, Waitlist` - consistent point-in-time view |

### 3.2 Service API (`EnrollmentService`)

| Call | Result outcomes | State change |
|---|---|---|
| `Enroll(string? learnerId)` | `Enrolled`, `Waitlisted`(+position), `AlreadyEnrolled`, `AlreadyWaitlisted`, `Ineligible`, `UnknownLearner`, `InvalidRequest` | Only `Enrolled`/`Waitlisted` change state (plus reconciliation promotions, reported in `Promoted`). |
| `Drop(string? learnerId)` | `Dropped`(+`Promoted`), `LeftWaitlist`, `NotEnrolled`, `InvalidRequest` | `Dropped` frees a seat then promotes; `LeftWaitlist` shortens the queue; others change nothing. |
| `Snapshot()` | `OfferingSnapshot` | none |

`IsSuccess` is true only for `Enrolled, Waitlisted, Dropped, LeftWaitlist`. The API accepts `string?` on
purpose: it is the trust boundary, and validation happens there.

---

## 4. Invariants

| ID | Invariant | Enforced by |
|---|---|---|
| I1 | `Enrolled.Count <= Capacity` | `Place` enrols only when `SeatsAvailable > 0`; `PromoteNext` throws `OfferingFullException` otherwise |
| I2 | A learner appears at most once across enrolled and waitlist | `Place` throws `DuplicateParticipationException`; the service checks first and returns `Already*` |
| I3 | Waitlist order is FIFO and never reordered; skipped waiters keep their slot | ordered `List`; `PromoteNext` removes only the chosen index |
| I4 | A failed or invalid operation leaves state unchanged | validation and guards run before any mutation; the domain throws before mutating |
| I5 | Ineligible learners are never enrolled or promoted | eligibility checked in `Enroll` and on every promotion via the injected predicate |
| I6 | No vacant seat while an eligible learner waits (after any command) | `FillVacantSeats` runs after `Drop` and before `Place` |

---

## 5. Waitlist-promotion rule

```
Drop(L):
  L invalid                                    -> InvalidRequest
  lock:
    L enrolled : remove L; promoted = FillVacantSeats();   -> Dropped(promoted)
    L waiting  : remove L from queue;                      -> LeftWaitlist
    otherwise                                              -> NotEnrolled

FillVacantSeats():
  while SeatsAvailable > 0:
      next = first waiter, in queue order, whose CURRENT record is eligible
      if none: break                 # ineligible waiters are skipped but stay in place
      move next: waitlist -> enrolled
  return promoted

Enroll(L):
  L invalid -> InvalidRequest;  lock:
    already enrolled / waitlisted -> AlreadyEnrolled / AlreadyWaitlisted   (no new record)
    unknown learner               -> UnknownLearner
    not eligible                  -> Ineligible        (not enrolled, not waitlisted)
    FillVacantSeats()             # earlier eligible waiters get any free seat first
    Place(L): free seat -> Enrolled, else append -> Waitlisted(position)
```

---

## 6. Concurrency and persistence

* **Concurrency:** each public command runs entirely inside `lock (_gate)` on a `System.Threading.Lock`, so
  check-then-act sequences are atomic. `Snapshot()` takes the same lock, so readers never see a
  half-applied command. Repositories are synchronous on purpose: you cannot `await` inside a `lock`, and the
  in-memory slice has no I/O. A database adapter would move to async plus a row lock (see Limitations L1/L2).
* **Failure atomicity:** the aggregate validates before it mutates. If the policy or learner repository
  throws mid-promotion, the seat release is already applied but the queue is intact and consistent (no
  duplicates, no lost learners); the next `Drop`/`Enroll` reconciles (I6). Covered by
  `Policy_failure_during_promotion_never_corrupts_state`.
* **Persistence:** in-memory repositories (assessment fallback). The offering is loaded and saved inside the
  lock, so a database adapter keeps the same shape. For multi-process use, replace the lock with a row lock
  (`SELECT ... FOR UPDATE`) or an optimistic `version` column with retry.
* **Concurrency tests:** contenders run on dedicated threads (`TaskCreationOptions.LongRunning`) released
  together by a `Barrier`, and `YieldingPolicy` sleeps inside the critical section so that a missing lock
  cannot hide behind lucky scheduling.

---

## 7. Security and static-analysis posture (Sonar / Checkmarx oriented)

| Concern | Treatment |
|---|---|
| Injection / log forging (CWE-117, CWE-74) | Identifiers validated against a closed alphabet before use; logs contain only enum values via `[LoggerMessage]`; invalid input is neither echoed nor logged. |
| ReDoS (CWE-1333) | No regular expressions; a bounded loop over a closed alphabet. |
| Hard-coded secrets / credentials | None; no network, files, environment or crypto. |
| Dangerous APIs | No reflection, `dynamic`, `unsafe`, `Process`, deserialisation, dynamic SQL or `Assembly.Load`. |
| Error handling | No bare or broad `catch`; typed domain exceptions. |
| Resource exhaustion | Identifier length bounded to 64; CLI reads line by line. Waitlist growth is bounded only by distinct registered learners (Limitations L4). |
| Concurrency defects (CWE-362) | Single lock around every read-modify-write; verified by contention tests. |
| Supply chain | One runtime package (Microsoft); versions pinned centrally; `NuGetAudit` enabled; CI also runs `dotnet list package --vulnerable`. |
| Code smells | Small methods, no duplicated literals, no dead code, sealed types, guard clauses. |

*Verification note:* the initial authoring environment had no .NET SDK, SonarQube or Checkmarx. The current
.NET build and test verification is recorded in `docs/AI_PROMPT_USE_RECORD.md`; SonarQube and Checkmarx remain
unrun. `sonar-project.properties`, the CI workflow and the README commands describe the available gates.

---

## 8. Traceability: acceptance criteria -> tests

| AC | Requirement | Tests |
|---|---|---|
| 1 | Enrol when capacity remains and prerequisite met | `Enrols_eligible_learners_while_capacity_remains`, `Offering_without_prerequisites_...`, `Place_enrols_while_seats_remain_...` |
| 2 | Waitlist once when full; duplicates create no records | `Eligible_learner_joins_the_waitlist_...`, `Duplicate_enrol_of_*`, `Same_learner_requested_concurrently_...` |
| 3 | Drop opens a seat and promotes the earliest eligible learner | `Drop_promotes_the_earliest_...`, `PromoteNext_*`, `Same_seat_dropped_concurrently_...` |
| 4 | Ineligible never enrolled/promoted; skip-or-retain applied consistently | `Ineligible_*`, `Waiter_whose_record_disappears_...`, `Seat_stays_open_...`, `Waiter_who_regained_eligibility_...` |
| 5 | Invalid requests / duplicate drops give clear results, no corruption | `Invalid_identifiers_...`, `Repeated_drop_...`, `Drop_of_a_never_registered_...`, `Policy_failure_during_promotion_...` |
| 6 | Tests: capacity, full, duplicates, FIFO, prerequisite failure, invalid/repeated drops, concurrency | all above + `ConcurrencyTests` |
| 7 | AI use recorded with verification | `docs/AI_PROMPT_USE_RECORD.md` |

---

## 9. Trade-offs

* **Single lock vs. finer-grained locking:** one offering = one lock; contention is irrelevant at this scale
  and correctness is easy to reason about.
* **Results vs. exceptions:** business outcomes are values; exceptions are for programming errors and
  invariant violations.
* **Skip-and-retain vs. remove:** retaining costs queue space and a re-check per promotion but never loses a
  learner's earned priority (A3).
* **Value objects vs. raw strings:** a few extra types make invalid identifiers unrepresentable inside the
  domain, at the cost of mapping at the boundary.
* **`List<T>` queue (O(n) lookups):** simple and ordered; fine for course-sized queues. A linked structure
  with an index would be the follow-up if queues grew large.
* **Sync repositories:** keeps the lock honest; async would require a different concurrency primitive.
* **Strategy for one rule:** a small amount of structure buys Open/Closed and easy testing without becoming
  a configurable engine.
