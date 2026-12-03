# Testing

## What is tested

| Suite | Count | Covers |
|---|---|---|
| `tests/ItemLens.Tests/Unit` (xUnit) | 49 | Statistics helpers checked against reference values, item analysis and miskey detection on hand-built data, the ETS classification rule, Mantel-Haenszel on data with and without bias, the full pilot pipeline against planted truth, and every `AttemptService` rule (time limit and grace period, invalid options and times, changed answers, single submit, scoring only active items, rapid-guess flags, reinstating held items, no keys sent to candidates). |
| `tests/ItemLens.Tests/Integration/EfCoreTests` (xUnit) | 4 | The real EF Core model and repositories: seeding with review holds, no duplicate seeding, a full attempt round trip, and the unique (AttemptId, ItemId) index. Runs on SQLite by default, and on SQL Server 2022 in CI when `ITEMLENS_TEST_SQLSERVER` is set. |
| `tests/ItemLens.Tests/Integration/ApiTests` (xUnit) | 4 | The hosted API through `WebApplicationFactory`: start, answer, submit, double submit (409) and problem-details errors (404). |
| `web/src/**/*.test.tsx` (Vitest) | 9 | Sortable `DataTable`, badges, the item-review filter, and the test runner's timing: the time on an item is sent with the answer, only the extra time is sent when an answer changes, and the clock restarts on the next question. |

The API was also exercised end to end with a script: a strong candidate, a rapid guesser (flagged: RTE 0.28) and a candidate with pre-knowledge of the leaked questions (flagged: 6 unusually fast correct answers), plus every error path (409 double submit, 409 answer after submit, 400 bad option, 400 unknown item, 400 negative time, 404 unknown attempt, 400 blank candidate, 404 unknown assessment, 409 reinstating an active question).

**Where each suite has run.** The 49 unit tests, the 9 front-end tests, the front-end build and the end-to-end script were run while building the project. The build machine could not reach NuGet, so the EF Core and API test packages could not be downloaded there. The 8 integration tests run in GitHub Actions (`.github/workflows/ci.yml`) and have to pass there.

## Problems found while building it

**1. A guard I added on intuition cost a fifth of the leaked questions.** I first ignored fast-correct answers on any question with p >= 0.80, reasoning that fast correct answers to easy questions prove nothing. Across 20 tuning pilots (seeds 1 to 20), leaked-question recall was 81.2% (130 of 160): every easy leaked question was invisible. The guard was not needed, because the z-score already adjusts for how fast each question normally is. Raising it to 0.95 gave 100% on the same seeds with no extra false alarms. To avoid tuning to those seeds, the final figures come from 50 different seeds (101 to 150): 400 of 400 leaked questions found, none wrongly.

**2. My first reliability comparison was misleading.** The "after" KR-20 came out lower than "before" (0.887 to 0.865). That was because "after" used only the 29 questions left, and KR-20 rises with test length. Comparing on the same 40 questions shows the real effect of fixing the keys and removing low-effort candidates (0.887 to 0.907). The shorter operational form is now reported separately.

**3. A test expectation was wrong, not the code.** One item-analysis test expected p = 0.63. Counting the fixture by hand gives 12 extra correct answers, not 13, so 0.62 is right. I fixed the test after checking the count.

## Known limits

- **Very hard questions hide bias.** Question 15 has planted bias but p = 0.24. Most candidates in both groups are guessing near the 20% floor, so the gap is small in the data (MH D-DIF -0.71, category A). Over the held-out pilots, recall for ETS C alone is 83.6%, and 95.6% for B or C.
- **Pre-knowledge has about 1 false alarm per 3,000 candidates** at p < 0.001. Flags are for human review, not automatic rejection.
- **Simulated data.** Real pilots would need the thresholds (NT10 cap, RTE 0.90, z < -2) checked again.
