import { useMemo, useState, type FormEvent } from "react";
import { useSearchParams } from "react-router-dom";
import { api, query, useApi, when, type ApiError, type Page, type Product, type StockItem, type StockMovement, type StorageLocation } from "../api";
import { useUser } from "../auth";
import { DataTable, type Column } from "../components/DataTable";
import { Icon, type IconName } from "../components/Icon";
import { FormError, Modal } from "../components/Modal";
import { Badge, PageHeader, useToast, type Tone } from "../components/ui";

type Operation = "stock-in" | "stock-out" | "adjustment" | "transfer";
const OPERATIONS: Record<Operation, string> = {
  "stock-in": "Stock in",
  "stock-out": "Stock out",
  adjustment: "Adjust",
  transfer: "Transfer",
};
const OPERATION_META: Record<Operation, { icon: IconName; help: string }> = {
  "stock-in": { icon: "arrowIn", help: "Add stock to a location. A new location also gets a low-stock threshold." },
  "stock-out": { icon: "arrowOut", help: "Remove stock that left the warehouse. Only locations holding this product are listed." },
  adjustment: { icon: "sliders", help: "Correct a count after a stock-take. Enter a negative number to reduce stock; a reason is required." },
  transfer: { icon: "swap", help: "Move stock between two locations. Total stock does not change." },
};

/** How each movement type is labelled and coloured everywhere in the app. */
export const MOVEMENT = {
  In: { label: "Stock in", tone: "ok", solid: "ok", icon: "arrowIn" },
  Out: { label: "Stock out", tone: "bad", solid: "bad", icon: "arrowOut" },
  Adjustment: { label: "Adjustment", tone: "info", solid: "info", icon: "sliders" },
  TransferOut: { label: "Transfer out", tone: "warn", solid: "warn", icon: "swap" },
  TransferIn: { label: "Transfer in", tone: "info", solid: "info", icon: "swap" },
} as const satisfies Record<StockMovement["type"], { label: string; tone: Tone; solid: string; icon: IconName }>;

// shortcut: loads the first 100 active products for the pickers and for showing names; add a
// searchable product picker once the catalog grows past that.
export function useProducts() {
  const { data } = useApi<Page<Product>>("/api/products?pageSize=100");
  const byId = new Map(data?.items.map((p) => [p.id, p]));
  return { products: data?.items.filter((p) => p.isActive) ?? [], name: (id: string) => byId.get(id)?.name ?? id.slice(0, 8) };
}

export function useLocations() {
  return useApi<StorageLocation[]>("/api/inventory/locations");
}

export function LocationSelect({ name, value, onChange, required, disabled, anyLabel, label = "Location", stocked, exclude }: {
  name: string; value?: string; onChange?: (code: string) => void; required?: boolean; disabled?: boolean; anyLabel?: string; label?: string;
  /** Only these locations (code -> quantity on hand), for operations that need existing stock. */
  stocked?: Map<string, number>; exclude?: string;
}) {
  const { data } = useLocations();
  const controlled = onChange ? { value: value ?? "", onChange: (e: React.ChangeEvent<HTMLSelectElement>) => onChange(e.target.value) } : { defaultValue: value ?? "" };
  return (
    <select name={name} required={required} disabled={disabled} aria-label={label} {...controlled}>
      <option value="">{anyLabel ?? "Choose a location…"}</option>
      {data
        ?.filter((l) => (!stocked || stocked.has(l.code)) && l.code !== exclude)
        .map((l) => (
          <option key={l.id} value={l.code}>
            {l.code}
            {stocked && ` (${stocked.get(l.code)} on hand)`}
          </option>
        ))}
    </select>
  );
}

export function Inventory() {
  const user = useUser();
  const [params, setParams] = useSearchParams();
  const [operation, setOperation] = useState<Operation | null>(null);
  const [managing, setManaging] = useState(false);
  const toast = useToast();
  const [version, setVersion] = useState(0);
  const catalog = useProducts();
  const tab = params.get("tab") === "history" ? "history" : "stock";

  function setTab(next: "stock" | "history") {
    setParams(next === "history" ? { tab: next } : {});
  }

  return (
    <>
      <PageHeader title="Inventory" description="Stock levels by location and every movement behind them.">
        {user?.canOperate && (
          <>
            {user.isManager && (
              <button onClick={() => setManaging(true)}>
                <Icon name="pin" size={16} /> Locations
              </button>
            )}
            <button className="primary" onClick={() => setOperation("stock-in")}>
              <Icon name="plus" size={16} /> Record stock movement
            </button>
          </>
        )}
      </PageHeader>

      <div className="tabs" role="tablist">
        <button role="tab" aria-selected={tab === "stock"} onClick={() => setTab("stock")}>
          Stock levels
        </button>
        <button role="tab" aria-selected={tab === "history"} onClick={() => setTab("history")}>
          Movement history
        </button>
      </div>

      {/* version forces both lists to reload after an operation. */}
      {tab === "stock" ? <StockList key={version} catalog={catalog} /> : <History key={version} catalog={catalog} />}

      {managing && <LocationsDialog onClose={() => setManaging(false)} />}

      {operation && (
        <OperationForm
          operation={operation}
          products={catalog.products}
          onClose={() => setOperation(null)}
          onDone={(message) => {
            setOperation(null);
            toast.success(message);
            setVersion((v) => v + 1);
          }}
        />
      )}
    </>
  );
}

export type Catalog = ReturnType<typeof useProducts>;

export function ProductSelect({ products, value, required, allowAny, onChange }: { products: Product[]; value?: string; required?: boolean; allowAny?: boolean; onChange?: (id: string) => void }) {
  const controlled = onChange ? { value: value ?? "", onChange: (e: React.ChangeEvent<HTMLSelectElement>) => onChange(e.target.value) } : { defaultValue: value ?? "" };
  return (
    <select name="productId" {...controlled} required={required} aria-label="Product">
      <option value="">{allowAny ? "Any product" : "Choose a product…"}</option>
      {products.map((p) => (
        <option key={p.id} value={p.id}>
          {p.sku} – {p.name} ({p.id})
        </option>
      ))}
    </select>
  );
}

function useFilters() {
  const [params, setParams] = useSearchParams();
  const get = (key: string) => params.get(key) ?? "";
  function apply(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    const next = new URLSearchParams(params.get("tab") ? { tab: params.get("tab")! } : {});
    for (const [key, value] of new FormData(event.currentTarget)) if (value) next.set(key, String(value));
    setParams(next);
  }
  function goTo(page: number) {
    params.set("page", String(page));
    setParams(params);
  }
  return { params, get, apply, goTo, page: Number(params.get("page") ?? 1) };
}

function stockStatus(item: StockItem) {
  if (item.quantity === 0) return <Badge tone="bad">Out of stock</Badge>;
  if (item.quantity < item.threshold) return <Badge tone="warn">Below threshold</Badge>;
  return <Badge tone="ok">In stock</Badge>;
}

/** Quantity with a small bar showing how it compares with twice the threshold. */
function Level({ item }: { item: StockItem }) {
  const tone = item.quantity === 0 ? "bad" : item.quantity < item.threshold ? "warn" : "ok";
  const pct = Math.min(100, (item.quantity / Math.max(1, item.threshold * 2)) * 100);
  return (
    <span className="level">
      <span className="bar-track"><span className={`bar-fill fill-${tone}`} style={{ width: `${pct}%` }} /></span>
      <b>{item.quantity.toLocaleString()}</b>
    </span>
  );
}

function StockList({ catalog }: { catalog: Catalog }) {
  const f = useFilters();
  const list = useApi<Page<StockItem>>(
    "/api/inventory" +
      query({ productId: f.get("productId"), location: f.get("location"), stockStatus: f.get("stockStatus"), page: f.page, pageSize: 20 })
  );

  const columns: Column<StockItem>[] = [
    { header: "Product", cell: (s) => <strong>{catalog.name(s.productId)}</strong> },
    { header: "Location", cell: (s) => <span className="bin">{s.location}</span> },
    { header: "On hand", cell: (s) => <Level item={s} />, align: "right" },
    { header: "Reorder at", cell: (s) => s.threshold, align: "right" },
    { header: "Status", cell: stockStatus },
    { header: "Updated", cell: (s) => when(s.updatedAt) },
  ];

  return (
    <>
      <form className="filters" onSubmit={f.apply} key={f.params.toString()}>
        <ProductSelect products={catalog.products} value={f.get("productId")} allowAny />
        <LocationSelect name="location" value={f.get("location")} anyLabel="Any location" />
        <select name="stockStatus" defaultValue={f.get("stockStatus")} aria-label="Stock status">
          <option value="">Any status</option>
          <option value="in-stock">In stock</option>
          <option value="below-threshold">Below threshold</option>
          <option value="out-of-stock">Out of stock</option>
        </select>
        <button type="submit"><Icon name="search" size={15} /> Filter</button>
      </form>
      <DataTable
        columns={columns}
        rows={list.data?.items}
        rowKey={(s) => s.id}
        loading={list.loading}
        error={list.error}
        onRetry={list.reload}
        empty="No stock matches these filters"
        page={list.data && { ...list.data, onPage: f.goTo }}
      />
    </>
  );
}

function History({ catalog }: { catalog: Catalog }) {
  const f = useFilters();
  // Date inputs give a day; send the whole day in the user's time zone.
  const from = f.get("from") && new Date(`${f.get("from")}T00:00:00`).toISOString();
  const to = f.get("to") && new Date(`${f.get("to")}T23:59:59.999`).toISOString();
  const list = useApi<Page<StockMovement>>(
    "/api/inventory/movements" +
      query({ productId: f.get("productId"), location: f.get("location"), type: f.get("type"), from, to, page: f.page, pageSize: 20 })
  );

  const columns: Column<StockMovement>[] = [
    { header: "When", cell: (m) => when(m.occurredAt) },
    { header: "Product", cell: (m) => catalog.name(m.productId) },
    { header: "Location", cell: (m) => <span className="bin">{m.location}</span> },
    { header: "Type", cell: (m) => <Badge tone={MOVEMENT[m.type].tone}>{MOVEMENT[m.type].label}</Badge> },
    { header: "Change", cell: (m) => <span className={`delta ${m.quantity >= 0 ? "pos" : "neg"}`}>{m.quantity > 0 ? `+${m.quantity}` : m.quantity}</span>, align: "right" },
    { header: "After", cell: (m) => m.quantityAfter, align: "right" },
    { header: "Reason / reference", cell: (m) => [m.reason, m.reference].filter(Boolean).join(" · ") || "—" },
    { header: "By", cell: (m) => m.performedBy ?? "—" },
  ];

  return (
    <>
      <form className="filters" onSubmit={f.apply} key={f.params.toString()}>
        <ProductSelect products={catalog.products} value={f.get("productId")} allowAny />
        <LocationSelect name="location" value={f.get("location")} anyLabel="Any location" />
        <select name="type" defaultValue={f.get("type")} aria-label="Movement type">
          <option value="">Any type</option>
          {(Object.keys(MOVEMENT) as (keyof typeof MOVEMENT)[]).map((t) => (
            <option key={t} value={t}>{MOVEMENT[t].label}</option>
          ))}
        </select>
        <label className="inline">
          From <input type="date" name="from" defaultValue={f.get("from")} />
        </label>
        <label className="inline">
          To <input type="date" name="to" defaultValue={f.get("to")} />
        </label>
        <button type="submit"><Icon name="search" size={15} /> Filter</button>
      </form>
      <DataTable
        columns={columns}
        rows={list.data?.items}
        rowKey={(m) => m.id}
        loading={list.loading}
        error={list.error}
        onRetry={list.reload}
        empty="No movements match these filters"
        page={list.data && { ...list.data, onPage: f.goTo }}
      />
    </>
  );
}

/** One key per opened form: resubmitting the same form after a timeout cannot apply the change twice. */
export function newKey() {
  return crypto.randomUUID?.() ?? `${Date.now()}-${Math.random().toString(36).slice(2)}`;
}

function OperationForm({
  operation: initial,
  products,
  onClose,
  onDone,
}: {
  operation: Operation;
  products: Product[];
  onClose: () => void;
  onDone: (message: string) => void;
}) {
  const [operation, setOperation] = useState(initial);
  // A new key per operation type; a retry of the same form resends the same key.
  const idempotencyKey = useMemo(newKey, [operation]);
  const [error, setError] = useState<string>();
  const [busy, setBusy] = useState(false);
  const [productId, setProductId] = useState("");
  const [from, setFrom] = useState("");
  // Where this product has stock: stock out, adjust and transfer can only start from these.
  const stock = useApi<Page<StockItem>>(productId ? `/api/inventory?productId=${productId}&pageSize=100` : null);
  const stocked = new Map(stock.data?.items.filter((i) => i.quantity > 0 || operation === "adjustment").map((i) => [i.location, i.quantity]));
  const needsStock = operation !== "stock-in";

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    const form = Object.fromEntries(new FormData(event.currentTarget)) as Record<string, string>;
    const numberOrNull = (v?: string) => (v ? Number(v) : null);
    const body =
      operation === "adjustment"
        ? { ...form, quantityDelta: Number(form.quantityDelta) }
        : { ...form, quantity: Number(form.quantity), threshold: numberOrNull(form.threshold) };

    setBusy(true);
    setError(undefined);
    try {
      await api.post(`/api/inventory/${operation === "adjustment" ? "adjustments" : operation === "transfer" ? "transfers" : operation}`, body, {
        "Idempotency-Key": idempotencyKey,
      });
      onDone(`${OPERATIONS[operation]} recorded.`);
    } catch (e) {
      setError((e as ApiError).message);
      setBusy(false);
    }
  }

  return (
    <Modal title="Record stock movement" onClose={onClose}>
      <form onSubmit={submit} className="form" key={operation}>
        <div className="ops" role="group" aria-label="Operation">
          {(Object.keys(OPERATIONS) as Operation[]).map((op) => (
            <button key={op} type="button" aria-pressed={op === operation} onClick={() => { setOperation(op); setFrom(""); setError(undefined); }}>
              <Icon name={OPERATION_META[op].icon} />
              {OPERATIONS[op]}
            </button>
          ))}
        </div>
        <p className="op-note"><Icon name="info" size={16} /><span>{OPERATION_META[operation].help}</span></p>

        <label>
          Product
          <ProductSelect products={products} required value={productId} onChange={(id) => { setProductId(id); setFrom(""); }} />
        </label>

        {operation === "transfer" ? (
          <div className="two">
            <label>
              From location
              <LocationSelect name="fromLocation" required label="From location" stocked={stocked} disabled={!productId} value={from} onChange={setFrom} anyLabel={productId ? undefined : "Choose a product first…"} />
            </label>
            <label>
              To location
              <LocationSelect name="toLocation" required label="To location" exclude={from} disabled={!productId} anyLabel={productId ? undefined : "Choose a product first…"} />
            </label>
          </div>
        ) : (
          <label>
            Location
            <LocationSelect name="location" required stocked={needsStock ? stocked : undefined} disabled={!productId} anyLabel={productId ? undefined : "Choose a product first…"} />
          </label>
        )}

        {operation === "adjustment" ? (
          <label>
            Change (use a negative number to remove stock)
            <input name="quantityDelta" type="number" step="1" required />
          </label>
        ) : (
          <label>
            Quantity
            <input name="quantity" type="number" min="1" step="1" required />
          </label>
        )}

        {operation === "stock-in" && (
          <label>
            Low-stock threshold <small className="muted">(only used for a new location)</small>
            <input name="threshold" type="number" min="0" step="1" />
          </label>
        )}

        <label>
          Reason {operation !== "adjustment" && <small className="muted">(optional)</small>}
          <input name="reason" maxLength={500} required={operation === "adjustment"} />
        </label>
        <label>
          Reference <small className="muted">(optional, e.g. PO-1001)</small>
          <input name="reference" maxLength={100} />
        </label>

        <FormError message={error} />
        <div className="form-actions">
          <button type="button" onClick={onClose}>
            Cancel
          </button>
          <button type="submit" className="primary" disabled={busy}>
            {busy ? "Saving…" : OPERATIONS[operation]}
          </button>
        </div>
      </form>
    </Modal>
  );
}

function LocationsDialog({ onClose }: { onClose: () => void }) {
  const { data, reload } = useLocations();
  const [error, setError] = useState<string>();
  const [busy, setBusy] = useState(false);

  async function add(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    const formEl = event.currentTarget;
    const code = String(new FormData(formEl).get("code") ?? "").trim();
    setBusy(true);
    setError(undefined);
    try {
      await api.post("/api/inventory/locations", { code });
      formEl.reset();
      reload();
    } catch (e) {
      setError((e as ApiError).message);
    }
    setBusy(false);
  }

  return (
    <Modal title="Locations" onClose={onClose}>
      <form onSubmit={add} className="form">
        <label>
          New location
          <input name="code" required maxLength={100} placeholder="e.g. A-01" />
        </label>
        <FormError message={error} />
        <div className="form-actions">
          <button type="submit" className="primary" disabled={busy}>
            {busy ? "Adding…" : "Add"}
          </button>
        </div>
      </form>
      <section>
        <h2>Existing locations{data ? ` (${data.length})` : ""}</h2>
        {data?.length ? (
          <div className="chips">{data.map((l) => <span key={l.id} className="bin">{l.code}</span>)}</div>
        ) : (
          <p className="muted">No locations yet. Add one above to start receiving stock.</p>
        )}
      </section>
    </Modal>
  );
}
