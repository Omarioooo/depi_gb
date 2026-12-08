import { useState, type FormEvent } from "react";
import { useSearchParams } from "react-router-dom";
import { api, query, useApi, when, type ApiError, type Page } from "../api";
import { DataTable, type Column } from "../components/DataTable";
import { useProducts } from "./Inventory";

export type AlertStatus = "Active" | "Acknowledged" | "Resolved";

export type Alert = {
  id: string;
  productId: string;
  location: string;
  currentQuantity: number;
  threshold: number;
  status: AlertStatus;
  createdAt: string;
  acknowledgedBy?: string;
  resolvedAt?: string;
};

const TONE: Record<AlertStatus, string> = { Active: "warn", Acknowledged: "off", Resolved: "ok" };

export function Alerts() {
  const catalog = useProducts();
  const [params, setParams] = useSearchParams();
  const get = (key: string) => params.get(key) ?? "";
  // Open alerts first: an empty status filter in the URL means the user chose "Any status".
  const status = params.has("status") ? get("status") : "Active";
  const page = Number(params.get("page") ?? 1);
  const list = useApi<Page<Alert>>("/api/alerts" + query({ status, location: get("location"), page, pageSize: 20 }));
  const [busy, setBusy] = useState<string>();
  const [error, setError] = useState<string>();

  function apply(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    const form = new FormData(event.currentTarget);
    setParams({ status: String(form.get("status")), location: String(form.get("location") ?? "") });
  }

  async function acknowledge(alert: Alert) {
    setBusy(alert.id);
    setError(undefined);
    try {
      await api.post(`/api/alerts/${alert.id}/acknowledge`);
      list.reload();
    } catch (e) {
      setError((e as ApiError).message);
    } finally {
      setBusy(undefined);
    }
  }

  const columns: Column<Alert>[] = [
    { header: "Product", cell: (a) => catalog.name(a.productId) },
    { header: "Location", cell: (a) => <span className="bin">{a.location}</span> },
    { header: "Quantity", cell: (a) => a.currentQuantity, align: "right" },
    { header: "Threshold", cell: (a) => a.threshold, align: "right" },
    { header: "Status", cell: (a) => <span className={`tag ${TONE[a.status]}`}>{a.status}</span> },
    { header: "Raised", cell: (a) => when(a.createdAt) },
    { header: "Acknowledged by", cell: (a) => a.acknowledgedBy ?? "—" },
    {
      header: "",
      align: "right",
      cell: (a) =>
        a.status === "Active" && (
          <button onClick={() => acknowledge(a)} disabled={busy === a.id}>
            {busy === a.id ? "Acknowledging…" : "Acknowledge"}
          </button>
        ),
    },
  ];

  return (
    <>
      <h1>Alerts</h1>
      {error && <p className="banner error" role="alert">{error}</p>}
      <form className="filters" onSubmit={apply}>
        <select name="status" defaultValue={status} aria-label="Status">
          <option value="">Any status</option>
          <option value="Active">Active</option>
          <option value="Acknowledged">Acknowledged</option>
          <option value="Resolved">Resolved</option>
        </select>
        <input name="location" placeholder="Location" defaultValue={get("location")} aria-label="Location" />
        <button>Filter</button>
      </form>
      <DataTable
        columns={columns}
        rows={list.data?.items}
        rowKey={(a) => a.id}
        loading={list.loading}
        error={list.error}
        onRetry={list.reload}
        empty="No alerts match these filters."
        page={list.data && { ...list.data, onPage: (p) => { params.set("page", String(p)); setParams(params); } }}
      />
    </>
  );
}
