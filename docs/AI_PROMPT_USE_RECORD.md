# AI Prompt and Use Record

**AI tool:** Claude (Anthropic) used as an engineering assistant in one chat session.
**Data hygiene:** no credentials, secrets, personal data or proprietary code were placed in prompts. The only
attachment was the assessment brief (PDF).

> **Candour statement.** Sections A-C record what the AI produced and how it was checked *inside the
> session*. Section D is the candidate's own independent review and is deliberately left for the candidate to
> complete - the assessment asks for *independent* verification, and nobody should submit a statement of review
> they did not perform. Edit anything here that does not match what you actually did.
>
> **Most important fact about verification:** the .NET solution was **never compiled or run** by the AI
> (no .NET SDK, no network in its environment). What *was* executed is described in section C.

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

P1-P7 were one message. The brief supplied no starter project, so the AI chose the brief's own fallback
(service + in-memory store + thin CLI). It first produced a **Python 3.12 prototype** (executed and verified, see
C1-C5). P8 then asked for .NET 10, and the whole solution was re-implemented in C# 14 with the same design,
policy decisions and a ported test suite. The Python prototype is **not** part of this submission; it served as
an executable reference for the behaviour.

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
failure behaviour). The C# test suite is a port of those tests (74 xUnit methods).

### C-dotnet. What was actually checked on the .NET solution

| ID | Check | Result |
|---|---|---|
| E1 | Pygments C# lexer over all 27 `.cs` files: lexer error tokens, brace/paren/bracket balance | 0 problems |
| E2 | XML well-formedness of `.csproj`, `.props`, `.slnx`; JSON validity of `global.json` | all valid |
| E3 | Manual compile-oriented review of every file (nullability flow, overload resolution, definite assignment, Color-Color members, generator requirements) | issues found and fixed (see B2) |
| E4 | Count of tests | 63 `[Fact]` + 11 `[Theory]` = 74 methods |

### Not run (be explicit in your own submission)

`dotnet restore/build/test`, coverlet line **and** branch coverage, `-warnaserror` build, Stryker mutation
testing, `dotnet list package --vulnerable`, SonarQube, Checkmarx. **Therefore the "100 % coverage" and "no
Sonar/Checkmarx issues" goals are unmeasured for the .NET code.** The tests were written to hit every branch
(each `Outcome`, each guard, each CLI path), and the coverage gate is configured at 100 % line + branch, but
only a real run can confirm it. Compiler-synthesised record members and `[LoggerMessage]` output are excluded
by coverlet's defaults (`[CompilerGenerated]`/`[GeneratedCode]`).

## D. Candidate's independent review - COMPLETE BEFORE SUBMITTING

Replace each `[ ]` with your own result and notes.

- [ ] Installed the .NET 10 SDK; `dotnet --version` = ______
- [ ] `dotnet restore` succeeded (adjust package versions if not): ______
- [ ] `dotnet build -warnaserror` result (list and fix anything reported): ______
- [ ] `dotnet test` result (pass/fail counts): ______
- [ ] `dotnet test -p:CollectCoverage=true` (line ___ % / branch ___ %); added tests for any gap: ______
- [ ] Ran Stryker (or broke a rule by hand) and confirmed tests fail: ______
- [ ] Ran SonarQube/Checkmarx or your organisation's equivalents: ______
- [ ] Read every file in `src/` and can explain each guard and lock.
- [ ] Challenged policy A3 (skip-and-retain) and A5 (reconciliation): agree / changed to ______
- [ ] Hand-traced one FIFO scenario and one ineligible-at-front scenario through the code.
- [ ] Reviewed `docs/LIMITATIONS.md`; added anything you found: ______
- [ ] The brief references a scorecard file (`Course-Registration-Rubric-Score.md`) that was **not supplied**,
      so no self-score is included.
- [ ] Time spent / what you personally changed or rejected: ______

Signed (name/date): ______________________
