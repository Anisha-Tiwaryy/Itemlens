import { useEffect, useMemo, useState } from "react";
import { api, type ItemHealth, type PilotOverview } from "../../api/client";
import { Badge, Card, DataTable, Stat, type Column, type Tone } from "../../design-system/components";

const priorityTone: Record<string, Tone> = { P1: "danger", P2: "warning", P3: "info" };
const difTone: Record<string, Tone> = { A: "neutral", B: "warning", C: "danger" };

export const columns: Column<ItemHealth>[] = [
  { key: "pos", header: "Item", render: (r) => r.position, sortValue: (r) => r.position },
  { key: "priority", header: "Priority", render: (r) => (r.priority ? <Badge tone={priorityTone[r.priority]}>{r.priority}</Badge> : "-"), sortValue: (r) => r.priority ?? "P9" },
  { key: "status", header: "Status", render: (r) => r.status },
  { key: "p", header: "p", render: (r) => r.pValue.toFixed(2), sortValue: (r) => r.pValue },
  { key: "rpb", header: "r(pb)", render: (r) => r.pointBiserial.toFixed(2), sortValue: (r) => r.pointBiserial },
  { key: "dif", header: "DIF", render: (r) => <Badge tone={difTone[r.difCategory]}>{`${r.difCategory} (${r.deltaMH.toFixed(2)})`}</Badge>, sortValue: (r) => Math.abs(r.deltaMH) },
  { key: "reasons", header: "Why", render: (r) => (r.reasons.length ? r.reasons.join("; ") : <span className="il-muted">No issues</span>) },
];

/** Reviewer view: pilot quality, detector accuracy and the prioritised item queue. */
export function ItemReview({ assessmentId }: { assessmentId: string }) {
  const [items, setItems] = useState<ItemHealth[]>([]);
  const [overview, setOverview] = useState<PilotOverview | null>(null);
  const [filter, setFilter] = useState<"all" | "flagged">("flagged");
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    Promise.all([api.itemHealth(assessmentId), api.pilotOverview()])
      .then(([h, o]) => {
        setItems(h);
        setOverview(o);
      })
      .catch((e: Error) => setError(e.message));
  }, [assessmentId]);

  const shown = useMemo(() => (filter === "flagged" ? items.filter((i) => i.priority) : items), [items, filter]);

  if (error) return <p className="il-error">{error}</p>;
  if (!overview) return <p className="il-muted">Loading review...</p>;
  const r = overview.reliability;

  return (
    <>
      <Card title={`${overview.assessment}: pilot of ${overview.candidates.toLocaleString()} candidates`}>
        <div className="il-stats">
          <Stat label="KR-20 as piloted" value={r.kr20AsPiloted.toFixed(3)} />
          <Stat label="KR-20 after clean-up" value={r.kr20Cleaned.toFixed(3)} />
          <Stat label={`Operational form (${r.operationalItems} items)`} value={r.kr20Operational.toFixed(3)} />
          <Stat label="Items needing review" value={items.filter((i) => i.priority === "P1").length} />
        </div>
      </Card>
      <Card title="Detector accuracy against planted problems">
        <DataTable
          rows={overview.evaluation}
          rowKey={(e) => e.check}
          columns={[
            { key: "check", header: "Check", render: (e) => e.check },
            { key: "planted", header: "Planted", render: (e) => e.planted },
            { key: "found", header: "Correctly flagged", render: (e) => e.truePositives },
            { key: "fp", header: "False alarms", render: (e) => e.flagged - e.truePositives },
          ]}
        />
      </Card>
      <Card title="Item review queue">
        <div className="il-tabs" role="group" aria-label="Filter items">
          <label>
            <input type="radio" checked={filter === "flagged"} onChange={() => setFilter("flagged")} /> Flagged only
          </label>
          <label>
            <input type="radio" checked={filter === "all"} onChange={() => setFilter("all")} /> All items
          </label>
        </div>
        <DataTable rows={shown} rowKey={(i) => i.position} columns={columns} caption={`${shown.length} items`} />
      </Card>
    </>
  );
}
