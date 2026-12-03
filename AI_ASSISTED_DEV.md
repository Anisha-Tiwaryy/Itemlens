# How AI tools were used

Much of ItemLens was written with an AI coding assistant (Claude). This file records what it was used for and how its output was checked, because AI-generated code is only as good as its verification.

## What the assistant did

- Wrote the psychometric code (Mantel-Haenszel DIF, KR-20, distractor analysis) and the response-time checks, from the published methods.
- Scaffolded the ASP.NET Core layers, the EF Core configuration and the React components.
- Suggested test cases and helped debug failures.

## How the output was verified

- **Known answers.** The simulator plants every problem it creates, so each detector is scored for recall and precision, not just eyeballed. The final numbers come from 50 seeds that no setting was tuned on.
- **Hand checks.** Statistics helpers are tested against reference values (erf, the chi-square critical value 3.841, Poisson tails). Item analysis is tested on small fixtures counted by hand.
- **Measuring, not trusting.** Two choices in the first version were wrong and were caught by measuring them (see TESTING.md): an easy-question guard that hid leaked questions, and a reliability comparison that mixed test lengths. A wrong expected value in a generated test was caught by counting the fixture by hand.
- **End to end.** The API was driven with a script covering every success and error path before the front end was connected.

## What stays my responsibility

Choosing the methods and thresholds, deciding what counts as a fair comparison, and stating the limits honestly (see the Known limits in TESTING.md).
