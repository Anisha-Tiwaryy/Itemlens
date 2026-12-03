# ItemLens: Assessment Item Fairness and Integrity Platform

ItemLens takes the results of a pilot sitting of an online aptitude test and decides which questions are safe to score. It checks every question for four problems that make a hiring assessment unfair or inaccurate:

1. **Bias against a group of candidates** (differential item functioning, or DIF): equally able candidates from two groups get different results on the same question.
2. **A wrong answer key** (a miskey): strong candidates keep choosing an option the key marks as wrong.
3. **A leaked question**: some candidates answer it correctly in a fraction of the normal time.
4. **Low-effort test takers**: candidates who click through answers in a second or two, distorting the statistics.

Questions with serious problems are held for review and taken out of scoring automatically. Live candidates then sit the test through a React front end, and each submission is scored and checked with the same response-time rules the pilot used.

It is built as a layered **ASP.NET Core Web API (C#, .NET 8)** with **Entity Framework Core on SQL Server**, a **React + TypeScript** front end with a small design system, and **xUnit, Vitest and GitHub Actions CI**.

![Item review dashboard](docs/item-review.png)

## Results

The pilot is simulated, so every planted problem is known and each detector can be scored. The detectors never see the planted truth. Full output: [`reports/evaluation.md`](reports/evaluation.md).

**Demo pilot** (3,000 candidates, 40 questions, seed 2026):

| Check | Planted | Correctly flagged | False alarms |
|---|---|---|---|
| Biased questions (DIF, ETS B or C) | 5 | 4 | 0 |
| Miskeyed questions (correct key suggested) | 2 | 2 | 0 |
| Leaked questions | 8 | 8 | 0 |
| Rapid-guessing candidates | 90 | 90 | 0 |
| Candidates with pre-knowledge | 25 | 25 | 1 |

KR-20 reliability rises from **0.887** as piloted to **0.907** after fixing the two keys and setting aside 116 flagged candidates. The 26-question operational form scores at **0.844**.

**Held-out check** (50 further pilots, 150,000 simulated candidates, seeds the settings were never tuned on):

| Check | Recall | Precision |
|---|---|---|
| Biased questions (ETS B or C) | 95.6% | 98.4% |
| Miskeyed questions | 98.0% | 100% |
| Leaked questions | 100% | 100% |
| Rapid-guessing candidates | 99.9% | 100% |
| Candidates with pre-knowledge | 98.6% | 99.1% |

The one biased question missed in the demo (question 15) is very hard (p = 0.24). Near the guessing floor, both groups mostly guess, so the bias barely shows in the data. Mantel-Haenszel has the same blind spot in practice. See [TESTING.md](TESTING.md).

## How the review works

| Step | Method |
|---|---|
| Effort filter | Normative threshold NT10: a response faster than 10% of the question's mean time (capped at 10 s) is a rapid guess. Response-time effort (RTE) below 0.90 flags the candidate. |
| Pre-knowledge | A "fast-correct" answer is correct and at least 2 residual SDs faster than expected for that question **and that candidate's own pace**. Candidates with a Poisson tail p < 0.001 against the population rate are flagged. Questions most of them answered fast and correctly are reported as leaked. |
| Item analysis | Difficulty (p-value), corrected point-biserial discrimination, distractor analysis on the top and bottom 27%. A key that weak candidates prefer, while strong candidates pick one distractor, is a suspected miskey, and that distractor is suggested as the real key. |
| Fairness (DIF) | Mantel-Haenszel with two-stage purification. Candidates are matched on total score so that an overall ability gap between groups is not mistaken for bias. MH D-DIF and chi-square give the ETS A/B/C category. |
| Reliability | KR-20 and the standard error of measurement. |
| Review queue | P1 (miskey, ETS C, leaked) is held from scoring. P2 (ETS B, low discrimination). P3 (too easy or too hard). |

## Architecture

```
web/ (React + TypeScript, Vite)        design system: tokens, Button, Badge, Card, sortable DataTable
        |  REST + JSON
src/ItemLens.Api            Controllers -> services; error middleware returns RFC 7807 problem details
src/ItemLens.Application    Services, business rules, psychometrics, integrity checks, simulator
src/ItemLens.Infrastructure EF Core DbContext + repositories (SQL Server, SQLite) and in-memory repositories
src/ItemLens.Domain         Entities: Assessment, Item, Attempt, AttemptResponse
tests/ItemLens.Tests        xUnit: unit tests, EF Core integration tests, API tests (WebApplicationFactory)
tools/ItemLens.Evaluate     Regenerates reports/evaluation.md
```

Controllers only translate HTTP. The rules live in `AttemptService` and `AssessmentService`. Data access sits behind `IAssessmentRepository` and `IAttemptRepository`, so the same rules run on SQL Server, SQLite or in memory.

Business rules enforced by the API:
- Answers after the time limit (plus a 5-second grace period) are rejected with 409, and an attempt can be submitted only once.
- Changing an answer keeps the latest choice and adds the extra time to the item, so timing evidence stays honest.
- Candidates never receive answer keys. Scoring uses active questions only.
- A reviewer can reinstate a held question with a corrected key (`POST /api/assessments/{id}/items/{position}/reinstate`).

## API

| Method | Route | Purpose |
|---|---|---|
| GET | `/api/assessments` | List tests |
| GET | `/api/assessments/{id}` | Candidate view (no keys) |
| GET | `/api/assessments/{id}/item-health` | Reviewer view: statistics, DIF, flags, priority |
| POST | `/api/assessments/{id}/items/{position}/reinstate` | Clear a held question, with its key |
| POST | `/api/attempts` | Start an attempt (sets the deadline) |
| PUT | `/api/attempts/{id}/responses/{itemId}` | Record or change an answer with time taken |
| POST | `/api/attempts/{id}/submit` | Score, percentile and integrity flags |
| GET | `/api/reports/pilot` | Reliability and detector accuracy |
| GET | `/api/reports/integrity` | Low-effort, pre-knowledge and leaked-question summary |

`src/ItemLens.Api/ItemLens.Api.http` has ready-made requests.

## Run it

Requirements: .NET 8 SDK, Node 20.

**Quickest (no database):**
```bash
cd src/ItemLens.Api
dotnet run -- --Database:Provider=InMemory     # API on http://localhost:5080
cd ../../web && npm install && npm run dev      # UI on http://localhost:5173
```

**With SQL Server** (the default provider):
```bash
docker compose up -d                            # SQL Server 2022 on localhost:1433
cd src/ItemLens.Api && dotnet run               # creates the schema and seeds the pilot on first start
```

**Tests:**
```bash
dotnet test                                     # xUnit: unit, EF Core (SQLite) and API tests
cd web && npm test                              # Vitest + React Testing Library
dotnet run --project tools/ItemLens.Evaluate    # rebuilds reports/evaluation.md
```

CI runs all three, plus the EF Core tests against a real SQL Server 2022 container.

## Limitations

- The pilot data is simulated (a 3PL response model with lognormal response times). Real pilots would need the thresholds checked against real data.
- The ETS A/B/C rule is simplified (it tests significance against zero rather than against a delta of 1).
- The schema is created with `EnsureCreated`. EF Core migrations would be the next step for production.
- There is no authentication. Reviewer endpoints would need role-based access in production.

How AI tools were used in building this is documented in [AI_ASSISTED_DEV.md](AI_ASSISTED_DEV.md).
