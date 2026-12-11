import { Link } from "react-router-dom";
import { useApi, when, type Page, type StockMovement } from "../api";
import { Icon } from "../components/Icon";
import { EmptyState, ErrorState, PageHeader, Skeleton, StatCard } from "../components/ui";
import type { Alert } from "./Alerts";
import { MOVEMENT, useProducts } from "./Inventory";

type Summary = { generatedAt: string; activeProducts: number; stockLocations: number; totalQuantity: number; belowThreshold: number; outOfStock: number };

/** Donut drawn with stroke-dasharray arcs; segments are [value, colour class]. */
function Donut({ parts, total, label }: { parts: [number, string][]; total: number; label: string }) {
  const r = 52;
  const c = 2 * Math.PI * r;
  let offset = 0;
  return (
    <svg className="donut" viewBox="0 0 140 140" role="img" aria-label={label}>
      <circle cx="70" cy="70" r={r} fill="none" stroke="var(--raised)" strokeWidth="16" />
      {total > 0 &&
        parts.map(([v, color], i) => {
          const len = (v / total) * c;
          const el = (
            <circle key={i} cx="70" cy="70" r={r} fill="none" strokeWidth="16" stroke={color} strokeDasharray={`${len} ${c - len}`} strokeDashoffset={-offset} transform="rotate(-90 70 70)" />
          );
          offset += len;
          return el;
        })}
      <text x="70" y="68" textAnchor="middle" fontSize="24" fontWeight="600">{total.toLocaleString()}</text>
      <text x="70" y="86" textAnchor="middle" fontSize="11" style={{ fill: "var(--muted)" }}>locations</text>
    </svg>
  );
}

export function Dashboard() {
  const summary = useApi<Summary>("/api/reports/summary");
  const stocked = useApi<Page<unknown>>("/api/inventory?pageSize=1");
  const low = useApi<Page<unknown>>("/api/inventory?stockStatus=below-threshold&pageSize=1");
  const out = useApi<Page<unknown>>("/api/inventory?stockStatus=out-of-stock&pageSize=1");
  const submitted = useApi<Page<unknown>>("/api/purchase-orders?status=Submitted&pageSize=1");
  const approved = useApi<Page<unknown>>("/api/purchase-orders?status=Approved&pageSize=1");
  const partial = useApi<Page<unknown>>("/api/purchase-orders?status=PartiallyReceived&pageSize=1");
  const alerts = useApi<Page<Alert>>("/api/alerts?status=Active&pageSize=6");
  const moves = useApi<Page<StockMovement>>("/api/inventory/movements?pageSize=50");
  const catalog = useProducts();

  const s = summary.data;
  const pendingParts = [submitted, approved, partial];
  const pending = pendingParts.every((p) => p.data) ? pendingParts.reduce((n, p) => n + p.data!.totalCount, 0) : undefined;
  const error = summary.error ?? stocked.error ?? low.error ?? out.error ?? submitted.error;

  const total = stocked.data?.totalCount;
  const lowN = low.data?.totalCount ?? 0;
  const outN = out.data?.totalCount ?? 0;
  const healthy = total === undefined ? 0 : Math.max(0, total - lowN - outN);

  // Movement mix over the latest 50 movements, as a share of the busiest type.
  const mix = Object.keys(MOVEMENT).map((type) => ({ type, n: moves.data?.items.filter((m) => m.type === type).length ?? 0 }));
  const mixMax = Math.max(1, ...mix.map((m) => m.n));

  return (
    <>
      <PageHeader title="Dashboard" description={s ? `Inventory snapshot as of ${when(s.generatedAt)}` : "Inventory snapshot"} />

      {error && (
        <p className="banner error" role="alert">
          Some figures could not be loaded. Refresh the page to try again.
        </p>
      )}

      <section className="stats">
        <StatCard label="Active products" value={s?.activeProducts} icon="box" to="/products" hint="in the catalog" />
        <StatCard label="Units in stock" value={s?.totalQuantity} icon="warehouse" tone="info" to="/inventory" hint={s ? `across ${s.stockLocations} locations` : undefined} />
        <StatCard label="Low-stock items" value={low.data ? lowN + outN : undefined} icon="alert" tone={lowN + outN ? "warn" : "ok"} to="/inventory?stockStatus=below-threshold" hint={outN ? `${outN} out of stock` : "none out of stock"} />
        <StatCard label="Open purchase orders" value={pending} icon="cart" tone="info" to="/procurement" hint="awaiting approval or delivery" />
      </section>

      <div className="grid-2">
        <section className="panel">
          <div className="panel-head">
            <h2>Stock health</h2>
            <Link to="/inventory">View inventory</Link>
          </div>
          {stocked.error ? (
            <ErrorState message={stocked.error.message} onRetry={stocked.reload} />
          ) : total === undefined ? (
            <Skeleton height={148} />
          ) : (
            <div className="donut-wrap">
              <Donut
                total={total}
                label={`${healthy} healthy, ${lowN} below threshold, ${outN} out of stock`}
                parts={[[healthy, "var(--ok-solid)"], [lowN, "var(--warn-solid)"], [outN, "var(--bad-solid)"]]}
              />
              <ul className="legend">
                <li><span className="sw sw-ok" /> Healthy <b>{healthy}</b></li>
                <li><span className="sw sw-warn" /> Below threshold <b>{lowN}</b></li>
                <li><span className="sw sw-bad" /> Out of stock <b>{outN}</b></li>
              </ul>
            </div>
          )}
        </section>

        <section className="panel">
          <div className="panel-head">
            <h2>Active alerts{alerts.data ? ` (${alerts.data.totalCount})` : ""}</h2>
            <Link to="/alerts">Open alerts</Link>
          </div>
          {alerts.error ? (
            <ErrorState message={alerts.error.message} onRetry={alerts.reload} />
          ) : alerts.loading && !alerts.data ? (
            <Skeleton height={120} />
          ) : alerts.data?.items.length ? (
            <ul className="feed">
              {alerts.data.items.map((a) => (
                <li key={a.id}>
                  <span className={`feed-icon ${a.currentQuantity === 0 ? "bad" : "warn"}`}><Icon name="alert" size={16} /></span>
                  <span className="grow">
                    <span>{catalog.name(a.productId)} <span className="bin">{a.location}</span></span>
                    <small>{a.currentQuantity} left, threshold {a.threshold} · {when(a.createdAt)}</small>
                  </span>
                </li>
              ))}
            </ul>
          ) : (
            <EmptyState icon="check" title="All clear" text="No stock is below its threshold right now." />
          )}
        </section>
      </div>

      <div className="grid-2">
        <section className="panel">
          <div className="panel-head">
            <h2>Recent inventory activity</h2>
            <Link to="/inventory?tab=history">Full history</Link>
          </div>
          {moves.error ? (
            <ErrorState message={moves.error.message} onRetry={moves.reload} />
          ) : moves.loading && !moves.data ? (
            <Skeleton height={180} />
          ) : moves.data?.items.length ? (
            <ul className="feed">
              {moves.data.items.slice(0, 7).map((m) => {
                const meta = MOVEMENT[m.type];
                return (
                  <li key={m.id}>
                    <span className={`feed-icon ${meta.tone}`}><Icon name={meta.icon} size={16} /></span>
                    <span className="grow">
                      <span>{catalog.name(m.productId)} <span className="bin">{m.location}</span></span>
                      <small>{meta.label} · {m.performedBy ?? "system"} · {when(m.occurredAt)}</small>
                    </span>
                    <span className={`delta ${m.quantity >= 0 ? "pos" : "neg"}`}>{m.quantity > 0 ? `+${m.quantity}` : m.quantity}</span>
                  </li>
                );
              })}
            </ul>
          ) : (
            <EmptyState title="No activity yet" text="Stock movements will appear here as soon as stock is received or moved." />
          )}
        </section>

        <section className="panel">
          <div className="panel-head">
            <h2>Movement mix</h2>
            <small className="muted">last {moves.data?.items.length ?? 50}</small>
          </div>
          {moves.data ? (
            <div className="bars">
              {mix.map(({ type, n }) => (
                <div className="bar-row" key={type}>
                  <span>{MOVEMENT[type as keyof typeof MOVEMENT].label}</span>
                  <span className="bar-track"><span className="bar-fill" style={{ width: `${(n / mixMax) * 100}%`, background: `var(--${MOVEMENT[type as keyof typeof MOVEMENT].solid}-solid)` }} /></span>
                  <b>{n}</b>
                </div>
              ))}
            </div>
          ) : (
            <Skeleton height={140} />
          )}
        </section>
      </div>
    </>
  );
}
