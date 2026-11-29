# Course Waitlist - enrolment, drop and FIFO waitlist promotion (.NET 10)

One bounded slice of a course-registration system: **enrol, drop and FIFO waitlist promotion for a single
course offering**. C# 14 on .NET 10 (LTS). No frontend, catalog, payments, identity or database.

> The assessment supplied no starter project, so this uses the permitted fallback: a small service with an
> in-memory store plus a thin console adapter.

> **Build status - read this first.** The authoring environment had **no .NET SDK and no network**, so this
> solution has **not been compiled or run**. It was reviewed line by line and lexically checked, and its
> behaviour mirrors a Python prototype whose 66 tests, 100 % line coverage and 13/13 mutation checks did run
> (see `docs/AI_PROMPT_USE_RECORD.md`). Your first command should be `dotnet build -warnaserror`; fix anything
> it reports, then run the gates below. NuGet versions in `Directory.Packages.props` were not restored here -
> bump them to the latest if restore complains.

## Layout

```
CourseWaitlist.slnx
global.json                       uses SDK 10.0.100 or a newer installed SDK major version
Directory.Build.props             net10.0, nullable, implicit usings, latest-recommended analyzers
Directory.Packages.props          central package versions
src/CourseWaitlist/               library
    Domain/                       CourseOffering aggregate, value objects, IEligibilityPolicy, PrerequisitePolicy
    Application/                  EnrollmentService, results, repository ports
    Infrastructure/               in-memory repositories
src/CourseWaitlist.Cli/           thin console adapter + composition root
tests/CourseWaitlist.Tests/       xUnit: 74 test methods (unit, acceptance, concurrency, CLI)
docs/                             DESIGN_SPECIFICATION.md, AI_PROMPT_USE_RECORD.md, LIMITATIONS.md
```

## Prerequisites and setup

```bash
dotnet --version        # must print 10.0.x or newer (https://dotnet.microsoft.com/download/dotnet/10.0)
cd CourseWaitlist
dotnet restore
dotnet build -warnaserror
```

## Run the tests

```bash
dotnet test                                             # all tests
dotnet test --filter "FullyQualifiedName~Concurrency"   # only the concurrency tests

# Coverage gate: fails unless line AND branch coverage are 100 % (coverlet.msbuild, opencover output in TestResults/)
dotnet test -p:CollectCoverage=true

# Optional: mutation testing
dotnet tool install --global dotnet-stryker
cd tests/CourseWaitlist.Tests && dotnet stryker
```

## Static analysis / scanners

```bash
dotnet build -warnaserror                                   # built-in .NET analyzers, warnings as errors
dotnet list package --vulnerable --include-transitive       # known-vulnerable dependencies

# SonarQube / SonarCloud (needs your server URL and token)
dotnet tool install --global dotnet-sonarscanner
dotnet sonarscanner begin /k:"course-waitlist" /d:sonar.host.url="$SONAR_URL" /d:sonar.token="$SONAR_TOKEN" \
  /d:sonar.cs.opencover.reportsPaths="TestResults/coverage.opencover.xml"
dotnet build --no-incremental
dotnet test -p:CollectCoverage=true
dotnet sonarscanner end /d:sonar.token="$SONAR_TOKEN"
```

Checkmarx runs from your organisation's pipeline against the source tree; nothing in the repo needs to change
for it.

## Run the sample CLI

Run commands from the repository root (the directory containing `CourseWaitlist.slnx`). The CLI is a small
in-memory demo: it reads one command per line from standard input and exits when input ends or you enter `quit`.
No database or separate service is needed.

### Run interactively

Start the app with a capacity of one seat and require `CS101` as a prerequisite:

```powershell
dotnet run --project .\src\CourseWaitlist.Cli -- --capacity 1 --prereq CS101
```

Then enter these commands one at a time:

```text
learner a CS101
learner b CS101
enroll a
enroll b
drop a
status
quit
```

Both learners have completed `CS101`, so they are eligible. Learner `a` takes the only seat; `b` joins the
waitlist. Dropping `a` releases the seat and promotes `b` from the front of the FIFO queue.

### Run the sample in one command

PowerShell:

```powershell
@('learner a CS101', 'learner b CS101', 'enroll a', 'enroll b', 'drop a', 'status') |
  dotnet run --project .\src\CourseWaitlist.Cli -- --capacity 1 --prereq CS101
```

Bash (Linux/macOS):

```bash
printf 'learner a CS101\nlearner b CS101\nenroll a\nenroll b\ndrop a\nstatus\n' | dotnet run --project src/CourseWaitlist.Cli -- --capacity 1 --prereq CS101
```

Expected output:

```text
Learner registered.
Learner registered.
Enrolled: Learner enrolled.
Waitlisted: Course is full; learner added to the waitlist. (waitlist position 1)
Dropped: Learner dropped; seat released. Promoted: b.
CS201: 1/1 enrolled (0 free). Enrolled: [b]. Waitlist: [].
```

### CLI options and commands

* `--course CODE` sets the course offering; it defaults to `CS201`.
* `--capacity NUMBER` sets the number of seats; it defaults to `2` and must be at least `1`.
* `--prereq CODE` adds a required completed course. Repeat the option to require multiple courses. With no
  prerequisites, every registered learner is eligible.
* `learner ID [CODE,CODE]` registers or updates a learner and their completed courses. Course codes are
  comma-separated with no spaces; omit them if the learner has completed none.
* `enroll ID` enrolls an eligible learner if a seat is free, or adds them to the waitlist if the course is full.
* `drop ID` drops an enrollment or removes a learner from the waitlist; a newly freed seat may promote the
  next eligible learner.
* `status` prints the enrolled learners and waitlist; `help` prints command syntax; `quit` exits.

## Use it as a library

```csharp
using CourseWaitlist.Application;
using CourseWaitlist.Domain;
using CourseWaitlist.Infrastructure;

var learners = new InMemoryLearnerRepository();
learners.Save(new Learner(LearnerId.Create("alice"), [CourseCode.Create("CS101")]));
learners.Save(new Learner(LearnerId.Create("bob"), [CourseCode.Create("CS101")]));

var service = new EnrollmentService(
    new InMemoryOfferingRepository(new CourseOffering(CourseCode.Create("CS201"), capacity: 1)),
    learners,
    new PrerequisitePolicy([CourseCode.Create("CS101")]));

service.Enroll("alice").Outcome;          // Outcome.Enrolled
service.Enroll("bob").Outcome;            // Outcome.Waitlisted (position 1)
service.Drop("alice").Promoted;           // [ bob ]
```

## Key assumptions (details in docs/DESIGN_SPECIFICATION.md)

* **Prerequisite rule:** eligible iff the learner completed *every* required course code.
* **Ineligible learner at the front of the queue:** *skipped and retained* at their original position; never
  enrolled while ineligible; promoted later if they become eligible.
* Ineligible learners are rejected at request time and never join the waitlist.
* Eligibility is re-checked at promotion time against the learner's *current* record.
* Dropping while only waitlisted removes the learner from the waitlist.

## Deliverables map

| Deliverable | Location |
|---|---|
| Runnable code + focused automated tests | `src/`, `tests/` |
| Design specification | `docs/DESIGN_SPECIFICATION.md` |
| AI prompt and use record (+ verification evidence) | `docs/AI_PROMPT_USE_RECORD.md` |
| Setup / run instructions and test commands | this file |
| Limitations and follow-up risks | `docs/LIMITATIONS.md` |
