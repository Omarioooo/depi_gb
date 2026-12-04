import { when } from "../api";
import { DataTable, type Column } from "../components/DataTable";

// Not connected yet: the Notification service does not exist. When it does, load
// GET /api/alerts with these filters and wire Acknowledge to POST /api/alerts/{id}/acknowledge.
type Alert = {
  id: string;
  product: string;
  location: string;
  currentQuantity: number;
  threshold: number;
  status: "Active" | "Acknowledged" | "Resolved";
  createdAt: string;
};

const columns: Column<Alert>[] = [
  { header: "Product", cell: (a) => a.product },
  { header: "Location", cell: (a) => <span className="bin">{a.location}</span> },
  { header: "Quantity", cell: (a) => a.currentQuantity, align: "right" },
  { header: "Threshold", cell: (a) => a.threshold, align: "right" },
  { header: "Status", cell: (a) => a.status },
  { header: "Raised", cell: (a) => when(a.createdAt) },
  { header: "", align: "right", cell: () => <button disabled>Acknowledge</button> },
];

export function Alerts() {
  return (
    <>
      <h1>Alerts</h1>
      <p className="banner" role="status">
        Low-stock alerts are not connected yet. They will appear here once the Notification service is running.
      </p>
      <form className="filters" onSubmit={(e) => e.preventDefault()}>
        <select disabled aria-label="Status">
          <option>Active</option>
          <option>Acknowledged</option>
          <option>Resolved</option>
        </select>
        <input disabled placeholder="Location" aria-label="Location" />
        <button disabled>Filter</button>
      </form>
      <DataTable columns={columns} rows={[]} rowKey={(a) => a.id} empty="No alerts to show." />
    </>
  );
}
