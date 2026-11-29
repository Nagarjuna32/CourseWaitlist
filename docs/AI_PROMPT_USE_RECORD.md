# AI Prompt and Use Record

**AI tools:** Claude (Anthropic) was used during initial implementation; GitHub Copilot in Visual Studio was
used for the subsequent review and fixes recorded below.
**Data hygiene:** no credentials, secrets, personal data or proprietary code were placed in prompts. The initial
session used the assessment brief (PDF); the subsequent session used the assessment criteria and this local
workspace.

> **Candour statement.** Sections A-C record what the AI produced and how it was checked *inside the
> session*. Section D is the candidate's own independent review and is deliberately left for the candidate to
> complete - the assessment asks for *independent* verification, and nobody should submit a statement of review
> they did not perform. Edit anything here that does not match what you actually did.
>
> **Verification note:** the original authoring session had no .NET SDK or network, so it did not compile or run
> the .NET solution. Later Copilot-assisted work did run a .NET build and test suite; current evidence is in
> section C-current.

---

## A. Prompts used

| ID | Prompt (verbatim) | Attachment |
|---|---|---|
| P1 | "incorporate the enterprise design patterns and architecture patterns" | Assessment brief PDF ("Focused AI-Assisted Engineering Assessment: Course Waitlist") |
| P2 | "incorporate the SOLID principles" | - |
| P3 | "incorporate the industry best practices and coding standards" | - |
| P4 | "ensure there shouldn't be sonar, checkmarx issues" | - |
| P5 | "100% code coverage using unit tests" | - |
| P6 | "best AI used as an engineering assistant." | - |
| P7 | "generate final submission package." | - |
| P8 | "use .NET 10" | - |
| P9 | Summary: "Check whether anything is missing against these acceptance criteria and make the changes." The prompt included the supplied objective, acceptance criteria, scope boundaries and deliverables. | Assessment criteria in the chat; local workspace inspected in Visual Studio. |

P1-P7 were one message. The brief supplied no starter project, so the AI chose the brief's own fallback
(service + in-memory store + thin CLI). It first produced a **Python 3.12 prototype** (executed and verified, see
C1-C5). P8 then asked for .NET 10, and the whole solution was re-implemented in C# 14 with the same design
and policy decisions; the test suite was ported and subsequently extended. The Python prototype is **not** part
of this submission; it served as an executable reference for the behaviour.

P9 asked Copilot to compare the current solution to the supplied criteria. It found documentation drift rather
than an uncovered acceptance requirement: the design spec still named the old offering-repository `Get()` API,
and setup/build/test statements no longer reflected the current SDK and test suite. Those documentation
mismatches were corrected; no out-of-scope feature was added.

## B. AI engineering activities and disposition of the output

Activities: requirements analysis, architecture/design, code generation, test generation, self-review,
verification tooling, documentation.

### B1. Design suggestions

| ID | AI suggestion / summary | Disposition | Files / decisions informed |
|---|---|---|---|
| D1 | Ports-and-adapters layering (Domain / Application / Infrastructure + Cli), aggregate root, value objects, repository, strategy, result object; SOLID mapping. | **Accepted** | `docs/DESIGN_SPECIFICATION.md` 2.1/2.2; folder and project split |
| D2 | Ineligible learner at the front of the queue is **skipped and retained** at original position. | **Accepted** (the brief requires a stated policy) | Spec A3; `CourseOffering.PromoteNext`; `Ineligible_*` tests |
| D3 | Reconcile the waitlist before placing a new enrolment so a waiter who regained eligibility is not overtaken. | **Accepted** | Spec A5/I6; `FillVacantSeats`, `EnrollLocked` |
| D4 | Dropping a waitlisted learner means "leave waitlist"; other drops are idempotent no-ops. | **Accepted** | Spec A6 |
| D5 | Never echo or log caller input; constant messages; closed identifier alphabet. | **Accepted** | `IdentifierRules`, `OperationResult`, `[LoggerMessage]` |
| N1 | .NET-specific choices: `System.Threading.Lock`, `FrozenSet`, source-generated `[LoggerMessage]`, `ArgumentNullException.ThrowIfNull`, central package management, `global.json`, hand-written identifier check instead of Regex. | **Accepted** | Library code, `Directory.*.props` |
| N2 | Make `LearnerId`/`CourseCode` value objects (invalid ids unrepresentable) instead of raw strings. | **Accepted** | `Domain/LearnerId.cs`, `Domain/CourseCode.cs` |

### B2. Issues the AI found in its own output (by reading, not by compiling) and corrected

| ID | Issue | Disposition |
|---|---|---|
| C-a | `string.Create(culture, $"..." + $"...")` would not compile (concatenation yields a string, not an interpolated-string handler). | **Edited** - computed parts into locals, one handler per call (`CliRunner.FormatStatus`). |
| C-b | Collection expressions passed to `Assert.Equal` (no natural type, generic inference fails) and used to initialise `TheoryData<T>` (element type mismatch). | **Edited** - explicit `new[] { ... }` and `new() { ... }` initialisers. |
| C-c | `params string[]` on an xUnit theory method (fragile across xUnit versions). | **Edited** - single space-separated string argument. |
| C-d | A static field named `Timeout` shadowed `System.Threading.Timeout`; a `[CollectionDefinition]` referenced a const declared inside its own class. | **Edited** - renamed to `WaitLimit`; used a literal. |
| C-e | `id.Value` after `Assert.True(TryCreate(..., out var id))` would raise nullable warning CS8602 (an error under `-warnaserror`). | **Edited** - `id!`. |
| C-f | Concurrency tests would pass trivially without lock if scheduling were lucky. | **Edited (carried over from the prototype)** - `YieldingPolicy` sleeps inside the critical section. |

### B3. Alternatives the AI considered and **rejected**

| Alternative | Why rejected |
|---|---|
| `TreatWarningsAsErrors` in `Directory.Build.props` | Unseen warnings would break the very first build; applied as `-warnaserror` in CI/README instead. |
| `SonarAnalyzer.CSharp` / StyleCop as hard dependencies | Package versions could not be verified offline; listed as optional follow-up (L14). |
| `System.CommandLine`, Moq, FluentAssertions, xUnit v3 | Extra dependencies/pre-release risk with no requirement; a 40-line option parser and hand-written doubles suffice. |
| Async repositories with `SemaphoreSlim` | Added complexity with no I/O to justify it; documented as the follow-up for a real database (L2). |
| Configurable policy engine; real database/ORM/web API | Explicitly out of scope. |
| Removing an ineligible learner from the queue | Loses earned priority; contradicts A3. |
| Excluding `Program.Main` from coverage with an attribute | Hides code from the gate; tested via redirected `Console` instead. |

### B4. Follow-up fixes and criteria review

| Prompt / AI suggestion | Review and disposition | Files / verification |
|---|---|---|
| CI reported CA1716 for `IOfferingRepository.Get()`. | **Accepted and renamed** to `GetOffering`; all service, implementation and test references were updated. | Application port, in-memory adapter, service, repository test; production/test project builds and targeted test passed. |
| CI reported CA1711, CA1861 and CA1859 in tests. | **Edited after review.** Renamed the xUnit collection fixture and narrowed the concurrency helper parameter as suggested. Copilot initially addressed CA1861 with a static array, but review showed the reported site was `string.Join`'s constant params array; replaced that with a constant script string instead. | `CliTests.cs`, `ConcurrencyTests.cs`; CI build passed; coverage-gated run passed all 122 tests at 100% line/branch coverage. |
| P9 criteria comparison. | **Accepted.** No missing acceptance behavior was identified in the reviewed service/tests; the changes were limited to stale documentation and verification status. | README, design spec, AI use record and limitations; full test suite passed. |

### B5. Task decomposition

| Step | Work | Result |
|---|---|---|
| 1 | Extract the bounded scope, acceptance criteria, prerequisite rule and skip/retain decision. | One offering only; no frontend, catalog or database; assumptions recorded in the design spec. |
| 2 | Model enrollment, capacity and FIFO queue invariants in the domain aggregate. | `CourseOffering` owns seat and waitlist mutations; value objects validate identifiers. |
| 3 | Orchestrate enroll/drop and promotion through a serialized application service. | `EnrollmentService` uses repository and eligibility ports under one lock. |
| 4 | Add the minimal runnable adapter and focused verification. | CLI plus unit, acceptance, error-path and concurrency tests. |
| 5 | Review AI output against analyzers and requirements; verify changes. | Corrected the analyzer issues, checked documentation against the API, and ran the CI build plus coverage-gated tests (122 passed; 100% line/branch coverage). |

## C. Verification evidence

### C-prototype. Python reference implementation (executed in the session; not submitted)

| ID | Check | Result |
|---|---|---|
| C1 | `unittest` suite (66 tests) incl. concurrency | all passed, also with `-W error` |
| C2 | Line coverage via stdlib tracer | 100 % (429/429 lines) |
| C3 | Mutation smoke (13 injected defects incl. "locking removed") | 13/13 killed |
| C4 | 40 repeated full-suite runs | 0 failures |
| C5 | Stdlib AST scan (unused imports, complexity, broad `except`, risky calls, duplicated literals) | 0 findings |

These validate the **policy and algorithm** (skip-and-retain, reconciliation, FIFO, idempotent drops, atomic
failure behaviour). The C# suite began as a port of those tests and has since been extended; the current test
runner discovers 122 tests.

### C-dotnet. Initial checks on the .NET solution

The following checks were recorded during initial authoring, before the later fixes and additions documented
below. They are historical checks, not a substitute for the current build/test result.

| ID | Check | Result |
|---|---|---|
| E1 | Pygments C# lexer over all 27 `.cs` files: lexer error tokens, brace/paren/bracket balance | 0 problems |
| E2 | XML well-formedness of `.csproj`, `.props`, `.slnx`; JSON validity of `global.json` | all valid |
| E3 | Manual compile-oriented review of every file (nullability flow, overload resolution, definite assignment, Color-Color members, generator requirements) | issues found and fixed (see B2) |
| E4 | Count of tests | 63 `[Fact]` + 11 `[Theory]` = 74 methods |

### C-current. Verification in this Copilot-assisted review

| Check | Result |
|---|---|
| `dotnet --version` from the repository root | `11.0.100` selected through `global.json`; projects target `net10.0`. |
| `dotnet build --no-restore -warnaserror` | Succeeded: 0 warnings, 0 errors. |
| `dotnet test --no-build -p:CollectCoverage=true` | Passed: 122, failed: 0, skipped: 0; Coverlet reported 100% line, branch and method coverage. |
| Focused CLI and concurrency tests during the preceding analyzer fixes | Both passed; the full suite above also includes them. |
| Mutation testing, vulnerability scanning, SonarQube and Checkmarx | Not run in this review; no results for those checks are claimed. |

The previous statement that no .NET build or test had been run described the original authoring environment only; it
is superseded by this current verification result. The Python prototype's coverage and mutation results do not
establish coverage or mutation results for the C# submission.

## D. Independent review and candidate sign-off

A later Copilot review compared the implementation and deliverables with the acceptance criteria, inspected the
relevant source and tests, and ran the build and coverage-gated tests against the current workspace. This is
independent execution evidence relative to the original code-generation session, but it is still AI-assisted; it
is **not** represented as a personal review by the candidate. The test run verifies the checked-in behavior, not
every design assumption or external CI environment.

AI contributions included requirements/design suggestions, implementation and test generation, and later
documentation/analyzer fixes. Suggestions were not accepted automatically: dispositions are listed in sections
B1-B4. For example, the initial CA1861 fix suggestion used a static array, but inspection of the reported call
site showed the issue was a constant params array passed to `string.Join`; the final change instead uses a
constant script string. The production rename for CA1716 and the other test analyzer fixes were checked by
building with warnings as errors and running tests. Current results are in C-current; mutation testing and
security/static-analysis scanners remain unrun.

**Candidate's own review is still required before submission.** Please complete this section only after personally
reviewing the code and results; do not treat AI review or test execution as your own sign-off.

- Candidate reviewed the enrollment/drop/promotion code and capacity/queue invariants: ______
- Candidate challenged the prerequisite and skip-and-retain assumptions: ______
- Candidate independently ran or reviewed the build/tests and results: ______
- Additional concerns, edits, or rejected AI suggestions: ______
- Mutation test (Stryker or a deliberate defect), if run: ______
- Vulnerability scan / SonarQube / Checkmarx, if run: ______

Signed (name/date): ______________________
