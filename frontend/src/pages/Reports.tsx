import { useState, type FormEvent, type ReactNode } from "react";
import { api, query, useApi, when, type ApiError } from "../api";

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
function ReportCard({ title, text, path, children }: { title: string; text: string; path: (form: FormData) => string; children?: ReactNode }) {
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string>();

  async function submit(e: FormEvent<HTMLFormElement>) {
    e.preventDefault();
    setBusy(true);
    setError(undefined);
    try {
      await api.download(path(new FormData(e.currentTarget)));
    } catch (err) {
      setError((err as ApiError).message);
    } finally {
      setBusy(false);
    }
  }

  return (
    <form className="panel form" onSubmit={submit}>
      <div>
        <h2>{title}</h2>
        <p className="muted">{text}</p>
      </div>
      {children}
      {error && <p className="form-error" role="alert">{error}</p>}
      <div>
        <button className="primary" disabled={busy}>{busy ? "Preparing…" : "Download CSV"}</button>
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
      <h1>Reports</h1>
      {summary.error && (
        <p className="banner error" role="alert">
          The inventory summary could not be loaded: {summary.error.message}
        </p>
      )}
      <section className="stats">
        {[
          ["Active products", s?.activeProducts],
          ["Stock locations", s?.stockLocations],
          ["Units in stock", s?.totalQuantity],
          ["Below threshold", s?.belowThreshold, "warn"],
          ["Out of stock", s?.outOfStock, "bad"],
        ].map(([label, n, tone]) => (
          <div key={label} className={`stat ${n ? tone ?? "" : ""}`}>
            <span>{label}</span>
            <strong>{n ?? "—"}</strong>
          </div>
        ))}
      </section>
      {s && <p className="muted">Summary generated {when(s.generatedAt)}</p>}

      <section className="cards">
        <ReportCard
          title="Inventory report"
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
          title="Stock movements"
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
          title="Low stock"
          text="Locations below their threshold or empty, with current quantities"
          path={() => "/api/reports/low-stock?format=csv"}
        />
      </section>
    </>
  );
}
