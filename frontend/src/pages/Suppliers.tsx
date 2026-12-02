import { DataTable } from "../components/DataTable";

// Not connected yet: the Supplier service does not exist.
export function Suppliers() {
  return (
    <>
      <div className="page-head">
        <h1>Suppliers</h1>
        <button className="primary" disabled>
          New supplier
        </button>
      </div>
      <p className="banner" role="status">
        Supplier management is not available yet. It will work once the Supplier service is running.
      </p>
      <DataTable
        columns={["Name", "Contact", "Email", "Phone", "Status"].map((header) => ({ header, cell: () => null }))}
        rows={[]}
        rowKey={() => ""}
        empty="No suppliers to show."
      />
    </>
  );
}
