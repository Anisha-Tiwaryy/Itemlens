import { useEffect, useRef, useState } from "react";
import { api, ApiError, type AttemptStarted, type CandidateAssessment, type ScoreResult } from "../../api/client";
import { Badge, Button, Card, Stat } from "../../design-system/components";
import { formatClock, useCountdown } from "./useCountdown";

interface Props {
  assessmentId: string;
  /** Injectable clock so per-item timing can be tested. */
  now?: () => number;
}

/**
 * Candidate view. Time on each item is measured from when it is shown to when an option is picked,
 * and sent with the answer: the API's integrity checks depend on it.
 */
export function TestRunner({ assessmentId, now = Date.now }: Props) {
  const [assessment, setAssessment] = useState<CandidateAssessment | null>(null);
  const [candidateRef, setCandidateRef] = useState("");
  const [attempt, setAttempt] = useState<AttemptStarted | null>(null);
  const [index, setIndex] = useState(0);
  const [answers, setAnswers] = useState<Record<number, string>>({});
  const [result, setResult] = useState<ScoreResult | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);
  const shownAt = useRef(now());
  const secondsLeft = useCountdown(attempt?.deadline ?? null, now);

  useEffect(() => {
    api.getAssessment(assessmentId).then(setAssessment).catch((e: Error) => setError(e.message));
  }, [assessmentId]);

  // Restart the item clock whenever a new item is shown.
  useEffect(() => {
    shownAt.current = now();
  }, [index, now]);

  const submit = async () => {
    if (!attempt || result) return;
    setBusy(true);
    try {
      setResult(await api.submit(attempt.attemptId));
    } catch (e) {
      setError((e as Error).message);
    } finally {
      setBusy(false);
    }
  };

  // Auto-submit when time runs out.
  useEffect(() => {
    if (attempt && !result && secondsLeft === 0) void submit();
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [secondsLeft]);

  if (error && !assessment) return <p className="il-error">{error}</p>;
  if (!assessment) return <p className="il-muted">Loading test...</p>;

  if (result) {
    return (
      <Card title="Result">
        <div className="il-stats">
          <Stat label="Score" value={`${result.rawScore} / ${result.scoredItems}`} />
          <Stat label="Percent correct" value={`${result.percentCorrect}%`} />
          <Stat label="Percentile" value={result.percentile} />
          <Stat label="Response-time effort" value={result.responseTimeEffort.toFixed(2)} />
        </div>
        <p>
          {result.integrityFlags.length === 0 ? (
            <Badge tone="success">No integrity flags</Badge>
          ) : (
            result.integrityFlags.map((f) => (
              <span key={f} style={{ marginRight: 8 }}>
                <Badge tone="warning">{f}</Badge>
              </span>
            ))
          )}
        </p>
      </Card>
    );
  }

  if (!attempt) {
    return (
      <Card title={assessment.title}>
        <p className="il-muted">
          {assessment.items.length} questions, {assessment.timeLimitMinutes} minutes. The timer starts when you begin.
        </p>
        <label>
          Candidate ID{" "}
          <input value={candidateRef} onChange={(e) => setCandidateRef(e.target.value)} aria-label="Candidate ID" />
        </label>{" "}
        <Button
          disabled={busy || candidateRef.trim() === ""}
          onClick={async () => {
            setBusy(true);
            setError(null);
            try {
              setAttempt(await api.startAttempt(assessmentId, candidateRef));
              shownAt.current = now();
            } catch (e) {
              setError(e instanceof ApiError ? e.message : "Could not start the test.");
            } finally {
              setBusy(false);
            }
          }}
        >
          Begin test
        </Button>
        {error && <p className="il-error">{error}</p>}
      </Card>
    );
  }

  const item = assessment.items[index];
  const choose = async (option: string) => {
    const elapsed = Math.max(0, Math.round(now() - shownAt.current));
    shownAt.current = now(); // time spent after this counts towards a changed answer
    setAnswers((a) => ({ ...a, [item.id]: option }));
    try {
      await api.answer(attempt.attemptId, item.id, option, elapsed);
      setError(null);
    } catch (e) {
      setError((e as Error).message);
    }
  };

  return (
    <Card title={`Question ${index + 1} of ${assessment.items.length}`}>
      <div className="il-row">
        <span className="il-muted">{Object.keys(answers).length} answered</span>
        <Badge tone={secondsLeft < 120 ? "danger" : "info"}>
          <span aria-label="Time left">{formatClock(secondsLeft)}</span>
        </Badge>
      </div>
      <p>{item.stem}</p>
      <div role="radiogroup" aria-label="Options">
        {Object.entries(item.options).map(([label, text]) => (
          <label key={label} className={`il-option ${answers[item.id] === label ? "il-option--selected" : ""}`}>
            <input type="radio" name={`item-${item.id}`} checked={answers[item.id] === label} onChange={() => void choose(label)} /> {label}. {text}
          </label>
        ))}
      </div>
      {error && <p className="il-error">{error}</p>}
      <div className="il-row">
        <Button variant="secondary" disabled={index === 0} onClick={() => setIndex(index - 1)}>
          Previous
        </Button>
        {index < assessment.items.length - 1 ? (
          <Button onClick={() => setIndex(index + 1)}>Next</Button>
        ) : (
          <Button disabled={busy} onClick={() => void submit()}>
            Submit test
          </Button>
        )}
      </div>
    </Card>
  );
}
