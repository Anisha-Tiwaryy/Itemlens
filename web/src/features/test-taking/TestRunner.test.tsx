import { render, screen, waitFor } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { vi } from "vitest";
import { TestRunner } from "./TestRunner";
import { api } from "../../api/client";

vi.mock("../../api/client", async (orig) => {
  const actual = await orig<typeof import("../../api/client")>();
  return {
    ...actual,
    api: {
      getAssessment: vi.fn(),
      startAttempt: vi.fn(),
      answer: vi.fn(),
      submit: vi.fn(),
    },
  };
});

const assessment = {
  id: "a1", title: "Numerical Reasoning", timeLimitMinutes: 30,
  items: [
    { id: 1, position: 1, stem: "2 + 2?", options: { A: "3", B: "4", C: "5", D: "6" } },
    { id: 2, position: 2, stem: "3 x 3?", options: { A: "6", B: "8", C: "9", D: "12" } },
  ],
};

describe("TestRunner", () => {
  let clock = 0;
  const now = () => clock;

  beforeEach(() => {
    clock = 1_000_000;
    vi.mocked(api.getAssessment).mockResolvedValue(assessment);
    vi.mocked(api.startAttempt).mockResolvedValue({ attemptId: "t1", startedAt: "", deadline: new Date(clock + 30 * 60_000).toISOString() });
    vi.mocked(api.answer).mockResolvedValue(undefined);
    vi.mocked(api.submit).mockResolvedValue({
      attemptId: "t1", rawScore: 2, scoredItems: 2, percentCorrect: 100, percentile: 97.5,
      responseTimeEffort: 1, fastCorrectResponses: 0, integrityFlags: ["Low effort: 1 rapid guesses (RTE 0.50)"],
    });
  });

  afterEach(() => vi.clearAllMocks());

  async function begin() {
    render(<TestRunner assessmentId="a1" now={now} />);
    await userEvent.type(await screen.findByLabelText("Candidate ID"), "cand-1");
    await userEvent.click(screen.getByRole("button", { name: "Begin test" }));
    await screen.findByText("2 + 2?");
  }

  it("does not start without a candidate ID", async () => {
    render(<TestRunner assessmentId="a1" now={now} />);
    expect(await screen.findByRole("button", { name: "Begin test" })).toBeDisabled();
  });

  it("sends the time spent on an item with the answer", async () => {
    await begin();
    clock += 25_000;
    await userEvent.click(screen.getByLabelText(/B\. 4/));
    expect(api.answer).toHaveBeenCalledWith("t1", 1, "B", 25_000);
  });

  it("sends only the extra time when an answer is changed", async () => {
    await begin();
    clock += 20_000;
    await userEvent.click(screen.getByLabelText(/A\. 3/));
    clock += 4_000;
    await userEvent.click(screen.getByLabelText(/B\. 4/));
    expect(api.answer).toHaveBeenLastCalledWith("t1", 1, "B", 4_000);
  });

  it("restarts the item clock on the next question", async () => {
    await begin();
    clock += 60_000; // time on question 1 without answering
    await userEvent.click(screen.getByRole("button", { name: "Next" }));
    clock += 7_000;
    await userEvent.click(screen.getByLabelText(/C\. 9/));
    expect(api.answer).toHaveBeenCalledWith("t1", 2, "C", 7_000);
  });

  it("shows the score and integrity flags after submitting", async () => {
    await begin();
    await userEvent.click(screen.getByRole("button", { name: "Next" }));
    await userEvent.click(screen.getByRole("button", { name: "Submit test" }));
    await waitFor(() => expect(screen.getByText("2 / 2")).toBeInTheDocument());
    expect(screen.getByText(/Low effort/)).toBeInTheDocument();
  });
});
