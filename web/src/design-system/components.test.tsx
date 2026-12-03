import { render, screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { Badge, DataTable } from "./components";

const rows = [{ id: 1, name: "b", score: 2 }, { id: 2, name: "a", score: 9 }, { id: 3, name: "c", score: 5 }];
const names = () => screen.getAllByRole("row").slice(1).map((r) => r.firstChild!.textContent);

describe("DataTable", () => {
  it("sorts ascending then descending when a sortable header is clicked", async () => {
    render(
      <DataTable rows={rows} rowKey={(r) => r.id} columns={[
        { key: "name", header: "Name", render: (r) => r.name },
        { key: "score", header: "Score", render: (r) => r.score, sortValue: (r) => r.score },
      ]} />,
    );
    expect(names()).toEqual(["b", "a", "c"]);
    await userEvent.click(screen.getByRole("button", { name: "Score" }));
    expect(names()).toEqual(["b", "c", "a"]);
    await userEvent.click(screen.getByRole("button", { name: "Score" }));
    expect(names()).toEqual(["a", "c", "b"]);
  });

  it("only makes columns with a sort value clickable", () => {
    render(<DataTable rows={rows} rowKey={(r) => r.id} columns={[{ key: "name", header: "Name", render: (r) => r.name }]} />);
    expect(screen.queryByRole("button")).toBeNull();
  });
});

it("Badge applies the tone class", () => {
  render(<Badge tone="danger">P1</Badge>);
  expect(screen.getByText("P1")).toHaveClass("il-badge--danger");
});
