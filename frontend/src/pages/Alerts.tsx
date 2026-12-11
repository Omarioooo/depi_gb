import { useState, type FormEvent } from "react";
import { useSearchParams } from "react-router-dom";
import { api, query, useApi, when, type ApiError, type Page } from "../api";
import { DataTable, type Column } from "../components/DataTable";
import { Icon } from "../components/Icon";
import { Badge, PageHeader, useToast, type Tone } from "../components/ui";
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

const TONE: Record<AlertStatus, Tone> = { Active: "warn", Acknowledged: "info", Resolved: "ok" };
const STATUSES: AlertStatus[] = ["Active", "Acknowledged", "Resolved"];

export function Alerts() {
  const catalog = useProducts();
  const [params, setParams] = useSearchParams();
  const get = (key: string) => params.get(key) ?? "";
  // Open alerts first: an empty status filter in the URL means the user chose "Any status".
  const status = params.has("status") ? get("status") : "Active";
  const page = Number(params.get("page") ?? 1);
  const list = useApi<Page<Alert>>("/api/alerts" + query({ status, location: get("location"), page, pageSize: 20 }));
  const [busy, setBusy] = useState<string>();
  const toast = useToast();

  function apply(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    const form = new FormData(event.currentTarget);
    setParams({ status: String(form.get("status")), location: String(form.get("location") ?? "") });
  }

  async function acknowledge(alert: Alert) {
    setBusy(alert.id);
    try {
      await api.post(`/api/alerts/${alert.id}/acknowledge`);
      toast.success("Alert acknowledged.");
      list.reload();
    } catch (e) {
      toast.error((e as ApiError).message);
    } finally {
      setBusy(undefined);
    }
  }

  const columns: Column<Alert>[] = [
    {
      header: "Priority",
      cell: (a) => (a.status !== "Active" ? <span className="muted">—</span> : a.currentQuantity === 0 ? <Badge tone="bad">Critical</Badge> : <Badge tone="warn">Low</Badge>),
    },
    { header: "Product", cell: (a) => <strong>{catalog.name(a.productId)}</strong> },
    { header: "Location", cell: (a) => <span className="bin">{a.location}</span> },
    { header: "Stock", cell: (a) => <>{a.currentQuantity}<span className="sub">threshold {a.threshold}</span></>, align: "right" },
    { header: "Status", cell: (a) => <Badge tone={TONE[a.status]}>{a.status}</Badge> },
    { header: "Raised", cell: (a) => when(a.createdAt) },
    { header: "Acknowledged by", cell: (a) => a.acknowledgedBy ?? "—" },
    {
      header: "",
      align: "right",
      cell: (a) =>
        a.status === "Active" && (
          <button className="sm" onClick={() => acknowledge(a)} disabled={busy === a.id}>
            <Icon name="check" size={14} />
            {busy === a.id ? "Acknowledging…" : "Acknowledge"}
          </button>
        ),
    },
  ];

  return (
    <>
      <PageHeader title="Alerts" description="Low-stock warnings raised when a location falls below its threshold. Critical means the location is empty." />
      <div className="tabs" role="tablist" aria-label="Alert status">
        {["", ...STATUSES].map((st) => (
          <button
            key={st || "any"}
            role="tab"
            aria-selected={status === st}
            onClick={() => setParams({ status: st, location: get("location") })}
          >
            {st || "All"}
          </button>
        ))}
      </div>
      <form className="filters" onSubmit={apply} key={params.toString()}>
        <input type="hidden" name="status" value={status} />
        <input name="location" placeholder="Filter by location" defaultValue={get("location")} aria-label="Location" />
        <button className="primary">Apply</button>
      </form>
      <DataTable
        columns={columns}
        rows={list.data?.items}
        rowKey={(a) => a.id}
        loading={list.loading}
        error={list.error}
        onRetry={list.reload}
        empty={status === "Active" ? "No active alerts. Stock levels look healthy." : "No alerts match these filters"}
        page={list.data && { ...list.data, onPage: (p) => { params.set("page", String(p)); setParams(params); } }}
      />
    </>
  );
}
