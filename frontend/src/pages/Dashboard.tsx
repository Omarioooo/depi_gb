import { Link } from "react-router-dom";
import { useApi, type Page, type Product, type StockItem } from "../api";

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
        <h2>Active alerts</h2>
        <p className="muted">
          Alerts will appear here once the Notification service is connected. <Link to="/alerts">Open alerts</Link>
        </p>
      </section>
    </>
  );
}
