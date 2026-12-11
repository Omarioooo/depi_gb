import { useState, type FormEvent, type ReactNode } from "react";
import { api, query, useApi, when, type ApiError } from "../api";
import { Icon, type IconName } from "../components/Icon";
import { FormError } from "../components/Modal";
import { PageHeader, StatCard, useToast } from "../components/ui";

type Summary = {
  generatedAt: string;
  activeProducts: number;
  stockLocations: number;
  totalQuantity: number;
  belowThreshold: number;
  outOfStock: number;
};

// en-CA formats as YYYY-MM-DD, in local time like the date inputs.
const day = (offset: number) => new Date(Date.now() + offset * 86_400_000).toLocaleDateString("en-CA");

/** One report card: its filters plus a Download CSV button that shows its own error. */
function ReportCard({ title, text, icon, path, children }: { title: string; text: string; icon: IconName; path: (form: FormData) => string; children?: ReactNode }) {
  const toast = useToast();
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string>();

  async function submit(e: FormEvent<HTMLFormElement>) {
    e.preventDefault();
    setBusy(true);
    setError(undefined);
    try {
      await api.download(path(new FormData(e.currentTarget)));
      toast.success(`${title} downloaded.`);
    } catch (err) {
      setError((err as ApiError).message);
    } finally {
      setBusy(false);
    }
  }

  return (
    <form className="panel form" onSubmit={submit}>
      <div className="report-head">
        <span className="stat-icon"><Icon name={icon} size={18} /></span>
        <div>
          <h2>{title}</h2>
          <p className="muted">{text}</p>
        </div>
      </div>
      {children}
      <FormError message={error} />
      <div>
        <button className="primary" disabled={busy}>
          <Icon name="download" size={16} /> {busy ? "Preparing…" : "Download CSV"}
        </button>
      </div>
    </form>
  );
}

const value = (form: FormData, key: string) => String(form.get(key) ?? "");
// Date inputs give a day; the range covers that whole day in the user's time zone.
const startOf = (d: string) => (d ? new Date(`${d}T00:00:00`).toISOString() : "");
const endOf = (d: string) => (d ? new Date(`${d}T23:59:59.999`).toISOString() : "");

export function Reports() {
  const summary = useApi<Summary>("/api/reports/summary");
  const s = summary.data;

  return (
    <>
      <PageHeader title="Reports" description={s ? `Summary generated ${when(s.generatedAt)}` : "Current inventory position and CSV exports."} />
      {summary.error && (
        <p className="banner error" role="alert">
          The inventory summary could not be loaded. <button className="sm" onClick={summary.reload}>Try again</button>
        </p>
      )}
      <section className="stats">
        <StatCard label="Active products" value={s?.activeProducts} icon="box" />
        <StatCard label="Stock locations" value={s?.stockLocations} icon="pin" tone="info" />
        <StatCard label="Units in stock" value={s?.totalQuantity} icon="warehouse" tone="info" />
        <StatCard label="Below threshold" value={s?.belowThreshold} icon="alert" tone={s?.belowThreshold ? "warn" : "ok"} />
        <StatCard label="Out of stock" value={s?.outOfStock} icon="alert" tone={s?.outOfStock ? "bad" : "ok"} />
      </section>

      <h2 style={{ margin: "8px 0 12px" }}>Export data</h2>
      <section className="cards">
        <ReportCard
          title="Inventory report" icon="warehouse"
          text="Stock by product, category, location and status"
          path={(f) => "/api/reports/inventory" + query({ format: "csv", category: value(f, "category"), location: value(f, "location"), stockStatus: value(f, "stockStatus") })}
        >
          <div className="two">
            <input name="category" placeholder="Category" aria-label="Category" />
            <input name="location" placeholder="Location" aria-label="Location" />
          </div>
          <select name="stockStatus" aria-label="Stock status">
            <option value="">Any status</option>
            <option value="in-stock">In stock</option>
            <option value="below-threshold">Below threshold</option>
            <option value="out-of-stock">Out of stock</option>
          </select>
        </ReportCard>

        <ReportCard
          title="Stock movements" icon="swap"
          text="Every movement in a date range"
          path={(f) => "/api/reports/movements" + query({ format: "csv", from: startOf(value(f, "from")), to: endOf(value(f, "to")) })}
        >
          <div className="two">
            <label>
              From
              <input type="date" name="from" required defaultValue={day(-30)} />
            </label>
            <label>
              To
              <input type="date" name="to" required defaultValue={day(0)} />
            </label>
          </div>
        </ReportCard>

        <ReportCard
          title="Low stock" icon="alert"
          text="Locations below their threshold or empty, with current quantities"
          path={() => "/api/reports/low-stock?format=csv"}
        />
      </section>
    </>
  );
}
