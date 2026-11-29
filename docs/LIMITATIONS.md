# Limitations and Follow-up Risks (within scope)

| # | Limitation / risk | Impact | Suggested follow-up |
|---|---|---|---|
| L0 | **Not compiled or executed in the authoring environment** (no .NET SDK, no network). Package versions were not restored; analyzers, coverlet, Stryker, Sonar and Checkmarx were not run. | First build may surface compile errors or warnings (and `-warnaserror` will turn warnings into failures). The 100 % coverage and "no scanner findings" goals are **unmeasured**. | Run `dotnet build -warnaserror`, then the gates in the README; fix findings; update the AI record with real results. |
| L1 | **Single-process locking.** Atomicity comes from one in-process `Lock`. | Two processes/instances would race. | Row lock (`SELECT ... FOR UPDATE`) or an optimistic `version` column with retry, inside a DB transaction. |
| L2 | **In-memory persistence and synchronous ports.** State is lost on restart; no audit trail; you cannot `await` inside `lock`. | Not production-ready. | Database-backed repositories with async APIs and a transaction-scoped Unit of Work; append-only enrolment log. |
| L3 | **Reconciliation is lazy.** A seat can stay vacant (ineligible waiter at the front) until the next `Enroll`/`Drop`, even if that waiter becomes eligible meanwhile. | Short-lived under-utilisation. | Expose a `Reconcile()` command or trigger it from a "learner record changed" event. |
| L4 | **Retained ineligible waiters accumulate** (skip-and-retain); the queue is unbounded. | Positions can look worse than the effective position; memory growth. | Waitlist cap and/or expiry for waiters who stay ineligible; report an "effective position". |
| L5 | **Position semantics.** `WaitlistPosition` counts retained ineligible waiters ahead of you. | Reported position can overstate the real wait. | Compute an effective position or document it in UI copy. |
| L6 | **No hold window for promoted seats.** A promoted learner is enrolled immediately; no accept/decline step or notification. | Real systems usually notify and time-box. | Add a `PendingOffer` state with expiry. |
| L7 | **Simplistic prerequisite model.** All-of completed course codes only; no grades, equivalents, co-requisites, expiry, overrides. | Real rules are richer. | New `IEligibilityPolicy` implementations (service unchanged). |
| L8 | **Check-then-act across systems.** The learner registry is read inside the lock, but an external registry could change between read and write. | Momentary stale eligibility. | Version/ETag on learner records or read within the same DB transaction. |
| L9 | **Capacity is fixed.** Raising capacity is unsupported (it would also need reconciliation). | Operational gap. | Add `ChangeCapacity` that reconciles afterwards. |
| L10 | **Strict identifiers** (`[A-Za-z0-9_-]{1,64}`, case-sensitive). | Ids such as e-mail addresses are rejected as `InvalidRequest`. | Map external ids to internal safe ids at the boundary. |
| L11 | **Dropping a waitlisted learner means "leave the waitlist"** (assumption A6). | Stakeholders might expect `NotEnrolled`. | Confirm with the product owner; trivially switchable in `DropLocked`. |
| L12 | **`List<T>` queue** gives O(n) membership checks. | Fine for course-sized queues only. | Indexed ordered structure if queues grow large. |
| L13 | **Minimal observability:** one structured log line per command (outcome only, deliberately no identifiers). | Limited diagnostics. | Metrics (`System.Diagnostics.Metrics`) and hashed/opaque ids in logs if needed. |
| L14 | **Analyzer packages are not bundled.** Only built-in .NET analyzers (`latest-recommended`) are enabled so the build has no unverified package versions. | Fewer rules than Sonar's. | Optionally add `SonarAnalyzer.CSharp` to `Directory.Packages.props` and fix findings. |
