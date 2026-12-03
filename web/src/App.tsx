import { useEffect, useState } from "react";
import { api, type AssessmentSummary } from "./api/client";
import { Button } from "./design-system/components";
import { ItemReview } from "./features/item-review/ItemReview";
import { TestRunner } from "./features/test-taking/TestRunner";

export function App() {
  const [assessment, setAssessment] = useState<AssessmentSummary | null>(null);
  const [tab, setTab] = useState<"take" | "review">("review");
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    api.listAssessments().then((a) => setAssessment(a[0] ?? null)).catch((e: Error) => setError(e.message));
  }, []);

  return (
    <main className="il-layout">
      <h1>ItemLens</h1>
      <p className="il-muted">Assessment item fairness and integrity review</p>
      <nav className="il-tabs">
        <Button variant={tab === "review" ? "primary" : "secondary"} onClick={() => setTab("review")}>Item review</Button>
        <Button variant={tab === "take" ? "primary" : "secondary"} onClick={() => setTab("take")}>Take the test</Button>
      </nav>
      {error && <p className="il-error">Could not reach the API: {error}</p>}
      {assessment && (tab === "review" ? <ItemReview assessmentId={assessment.id} /> : <TestRunner assessmentId={assessment.id} />)}
    </main>
  );
}
