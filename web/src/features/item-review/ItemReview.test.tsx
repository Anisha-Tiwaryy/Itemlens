import { render, screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { vi } from "vitest";
import { ItemReview } from "./ItemReview";
import { api, type ItemHealth } from "../../api/client";

vi.mock("../../api/client", async (orig) => {
  const actual = await orig<typeof import("../../api/client")>();
  return { ...actual, api: { itemHealth: vi.fn(), pilotOverview: vi.fn() } };
});

const item = (position: number, priority: ItemHealth["priority"], reasons: string[] = []): ItemHealth => ({
  position, stem: `Q${position}`, status: priority === "P1" ? "UnderReview" : "Active", storedKey: "A", pValue: 0.5,
  pointBiserial: 0.4, deltaMH: priority === "P1" ? -2.1 : 0.1, difCategory: priority === "P1" ? "C" : "A", difFavours: "Neither",
  miskeySuspected: false, suggestedKey: null, possiblyLeaked: false, priority, reasons,
});

it("shows only flagged items until the reviewer asks for all", async () => {
  vi.mocked(api.itemHealth).mockResolvedValue([item(1, null), item(2, "P1", ["Large DIF (ETS C)"]), item(3, "P3", ["Too easy"])]);
  vi.mocked(api.pilotOverview).mockResolvedValue({
    assessment: "Numerical", candidates: 3000, items: 3,
    reliability: { kr20AsPiloted: 0.887, kr20Cleaned: 0.907, kr20Operational: 0.85, semOperational: 2, operationalItems: 2, includedCandidates: 2884 },
    evaluation: [{ check: "Miskeyed items", planted: 2, flagged: 2, truePositives: 2, recall: 1, precision: 1 }],
  });

  render(<ItemReview assessmentId="a1" />);

  expect(await screen.findByText("2 items")).toBeInTheDocument();
  expect(screen.getByText("Large DIF (ETS C)")).toBeInTheDocument();
  expect(screen.getByText("0.907")).toBeInTheDocument();

  await userEvent.click(screen.getByLabelText("All items"));
  expect(screen.getByText("3 items")).toBeInTheDocument();
});
