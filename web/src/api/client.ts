export interface AssessmentSummary { id: string; code: string; title: string; timeLimitMinutes: number; scoredItemCount: number }
export interface CandidateItem { id: number; position: number; stem: string; options: Record<string, string> }
export interface CandidateAssessment { id: string; title: string; timeLimitMinutes: number; items: CandidateItem[] }
export interface AttemptStarted { attemptId: string; startedAt: string; deadline: string }
export interface ScoreResult {
  attemptId: string; rawScore: number; scoredItems: number; percentCorrect: number; percentile: number;
  responseTimeEffort: number; fastCorrectResponses: number; integrityFlags: string[];
}
export interface ItemHealth {
  position: number; stem: string; status: string; storedKey: string; pValue: number; pointBiserial: number;
  deltaMH: number; difCategory: "A" | "B" | "C"; difFavours: string; miskeySuspected: boolean; suggestedKey: string | null;
  possiblyLeaked: boolean; priority: "P1" | "P2" | "P3" | null; reasons: string[];
}
export interface DetectionScore { check: string; planted: number; flagged: number; truePositives: number; recall: number; precision: number }
export interface PilotOverview {
  assessment: string; candidates: number; items: number;
  reliability: { kr20AsPiloted: number; kr20Cleaned: number; kr20Operational: number; semOperational: number; operationalItems: number; includedCandidates: number };
  evaluation: DetectionScore[];
}

/** Error carrying the API's problem-details message. */
export class ApiError extends Error {
  constructor(public status: number, message: string) {
    super(message);
  }
}

async function request<T>(path: string, init?: RequestInit): Promise<T> {
  const res = await fetch(path, { headers: { "Content-Type": "application/json" }, ...init });
  if (!res.ok) {
    let detail = res.statusText;
    try {
      detail = (await res.json()).detail ?? detail;
    } catch {
      /* body was not JSON */
    }
    throw new ApiError(res.status, detail);
  }
  return res.status === 204 ? (undefined as T) : ((await res.json()) as T);
}

export const api = {
  listAssessments: () => request<AssessmentSummary[]>("/api/assessments"),
  getAssessment: (id: string) => request<CandidateAssessment>(`/api/assessments/${id}`),
  itemHealth: (id: string) => request<ItemHealth[]>(`/api/assessments/${id}/item-health`),
  pilotOverview: () => request<PilotOverview>("/api/reports/pilot"),
  startAttempt: (assessmentId: string, candidateRef: string) =>
    request<AttemptStarted>("/api/attempts", { method: "POST", body: JSON.stringify({ assessmentId, candidateRef }) }),
  answer: (attemptId: string, itemId: number, option: string, elapsedMs: number) =>
    request<void>(`/api/attempts/${attemptId}/responses/${itemId}`, { method: "PUT", body: JSON.stringify({ option, elapsedMs }) }),
  submit: (attemptId: string) => request<ScoreResult>(`/api/attempts/${attemptId}/submit`, { method: "POST" }),
};
