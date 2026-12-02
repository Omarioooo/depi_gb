import { DataTable } from "../components/DataTable";

// Not connected yet: the Procurement service does not exist.
export function Procurement() {
  return (
    <>
      <div className="page-head">
        <h1>Purchase orders</h1>
        <button className="primary" disabled>
          New purchase order
        </button>
      </div>
      <p className="banner" role="status">
        Purchase orders and receiving are not available yet. They will work once the Procurement service is running.
      </p>
      <DataTable
        columns={["Order", "Supplier", "Status", "Lines", "Created", "Created by"].map((header) => ({ header, cell: () => null }))}
        rows={[]}
        rowKey={() => ""}
        empty="No purchase orders to show."
      />
    </>
  );
}
