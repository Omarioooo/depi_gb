import { Link } from "react-router-dom";
import { useApi, when, type Page, type Product, type StockItem } from "../api";
import type { Alert } from "./Alerts";
import { useProducts } from "./Inventory";

// A tone only shows when there is something to act on: zero items below threshold is good news.
function Stat({ label, value, to, tone }: { label: string; value?: number; to: string; tone?: "warn" | "bad" }) {
  return (
    <Link to={to} className={`stat ${value ? tone ?? "" : ""}`}>
      <span>{label}</span>
      <strong>{value ?? "—"}</strong>
    </Link>
  );
}

export function Dashboard() {
  // pageSize=1: only the totals are needed.
  const active = useApi<Page<Product>>("/api/products?isActive=true&pageSize=1");
  const stocked = useApi<Page<StockItem>>("/api/inventory?pageSize=1");
  const low = useApi<Page<StockItem>>("/api/inventory?stockStatus=below-threshold&pageSize=1");
  const out = useApi<Page<StockItem>>("/api/inventory?stockStatus=out-of-stock&pageSize=1");
  const alerts = useApi<Page<Alert>>("/api/alerts?status=Active&pageSize=5");
  const catalog = useProducts();
  const error = active.error ?? stocked.error ?? low.error ?? out.error;

  return (
    <>
      <h1>Dashboard</h1>
      {error && (
        <p className="banner error" role="alert">
          Some figures could not be loaded: {error.message}
        </p>
      )}
      <section className="stats">
        <Stat label="Active products" value={active.data?.totalCount} to="/products" />
        <Stat label="Stock locations" value={stocked.data?.totalCount} to="/inventory" />
        <Stat label="Below threshold" value={low.data?.totalCount} to="/inventory?stockStatus=below-threshold" tone="warn" />
        <Stat label="Out of stock" value={out.data?.totalCount} to="/inventory?stockStatus=out-of-stock" tone="bad" />
      </section>

      <section className="panel">
        <h2>Active alerts{alerts.data ? ` (${alerts.data.totalCount})` : ""}</h2>
        {alerts.error ? (
          <p className="muted">Alerts could not be loaded: {alerts.error.message}</p>
        ) : alerts.data?.items.length ? (
          <ul className="alert-list">
            {alerts.data.items.map((a) => (
              <li key={a.id}>
                <span>
                  {catalog.name(a.productId)} <span className="bin">{a.location}</span>
                </span>
                <span className="muted">
                  {a.currentQuantity} of {a.threshold} · {when(a.createdAt)}
                </span>
              </li>
            ))}
          </ul>
        ) : (
          <p className="muted">{alerts.loading ? "Loading…" : "No active alerts."}</p>
        )}
        <Link to="/alerts">Open alerts</Link>
      </section>
    </>
  );
}
