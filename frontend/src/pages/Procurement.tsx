import { useState, type FormEvent } from "react";
import { useSearchParams } from "react-router-dom";
import { api, query, useApi, when, type ApiError, type GoodsReceipt, type OrderStatus, type Page, type PurchaseOrder, type Supplier } from "../api";
import { useUser } from "../auth";
import { DataTable, type Column } from "../components/DataTable";
import { FormError, Modal } from "../components/Modal";
import { LocationSelect, newKey, useProducts, type Catalog } from "./Inventory";

const STATUS: Record<OrderStatus, { label: string; tag: string }> = {
  Draft: { label: "Draft", tag: "off" },
  Submitted: { label: "Submitted", tag: "warn" },
  Approved: { label: "Approved", tag: "ok" },
  PartiallyReceived: { label: "Partially received", tag: "warn" },
  Completed: { label: "Completed", tag: "ok" },
  Cancelled: { label: "Cancelled", tag: "bad" },
};
const RECEIPT_TAG: Record<GoodsReceipt["status"], string> = { Applied: "ok", Pending: "warn", Failed: "bad" };

const shortId = (id: string) => id.slice(0, 8).toUpperCase();

// shortcut: loads the first 100 suppliers for the picker and for showing names, like useProducts.
function useSuppliers() {
  const { data } = useApi<Page<Supplier>>("/api/suppliers?pageSize=100");
  const byId = new Map(data?.items.map((s) => [s.id, s]));
  return { suppliers: data?.items ?? [], name: (id: string) => byId.get(id)?.name ?? shortId(id) };
}
type Suppliers = ReturnType<typeof useSuppliers>;

export function Procurement() {
  const user = useUser();
  const [params, setParams] = useSearchParams();
  const [creating, setCreating] = useState(false);
  const [openId, setOpenId] = useState<string | null>(null);
  const [notice, setNotice] = useState<string>();
  const suppliers = useSuppliers();
  const catalog = useProducts();
  const get = (key: string) => params.get(key) ?? "";
  const page = Number(params.get("page") ?? 1);

  const list = useApi<Page<PurchaseOrder>>(
    "/api/purchase-orders" +
      query({ supplierId: get("supplierId"), status: get("status"), from: get("from"), to: get("to"), page, pageSize: 20 })
  );

  function search(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    const next = new URLSearchParams();
    for (const [key, value] of new FormData(event.currentTarget)) if (value) next.set(key, String(value));
    setParams(next);
  }

  function goTo(p: number) {
    params.set("page", String(p));
    setParams(params);
  }

  const columns: Column<PurchaseOrder>[] = [
    { header: "Order", cell: (o) => <code>{shortId(o.id)}</code> },
    { header: "Supplier", cell: (o) => suppliers.name(o.supplierId) },
    { header: "Status", cell: (o) => <span className={`tag ${STATUS[o.status].tag}`}>{STATUS[o.status].label}</span> },
    {
      header: "Received",
      cell: (o) => {
        const ordered = o.lines.reduce((sum, l) => sum + l.quantityOrdered, 0);
        const received = o.lines.reduce((sum, l) => sum + l.quantityReceived, 0);
        return `${received} / ${ordered} (${o.lines.length} line${o.lines.length === 1 ? "" : "s"})`;
      },
    },
    { header: "Created", cell: (o) => when(o.createdAt) },
    { header: "Created by", cell: (o) => o.createdBy ?? "—" },
    { header: "", align: "right", cell: (o) => <button onClick={() => setOpenId(o.id)}>Open</button> },
  ];

  return (
    <>
      <div className="page-head">
        <h1>Purchase orders</h1>
        {user?.isManager && (
          <button className="primary" onClick={() => setCreating(true)}>
            New purchase order
          </button>
        )}
      </div>

      {notice && (
        <p className="banner" role="status">
          {notice}
        </p>
      )}

      <form className="filters" onSubmit={search} key={params.toString()}>
        <select name="supplierId" defaultValue={get("supplierId")} aria-label="Supplier">
          <option value="">Any supplier</option>
          {suppliers.suppliers.map((s) => (
            <option key={s.id} value={s.id}>
              {s.name}
            </option>
          ))}
        </select>
        <select name="status" defaultValue={get("status")} aria-label="Status">
          <option value="">Any status</option>
          {(Object.keys(STATUS) as OrderStatus[]).map((s) => (
            <option key={s} value={s}>
              {STATUS[s].label}
            </option>
          ))}
        </select>
        <label className="inline">
          From <input type="date" name="from" defaultValue={get("from")} />
        </label>
        <label className="inline">
          To <input type="date" name="to" defaultValue={get("to")} />
        </label>
        <button type="submit">Search</button>
      </form>

      <DataTable
        columns={columns}
        rows={list.data?.items}
        rowKey={(o) => o.id}
        loading={list.loading}
        error={list.error}
        onRetry={list.reload}
        empty="No purchase orders match these filters."
        page={list.data && { ...list.data, onPage: goTo }}
      />

      {creating && (
        <OrderForm
          suppliers={suppliers}
          catalog={catalog}
          onClose={() => setCreating(false)}
          onSaved={(o) => {
            setCreating(false);
            setNotice(`Order ${shortId(o.id)} was created as a draft.`);
            list.reload();
            setOpenId(o.id);
          }}
        />
      )}
      {openId && (
        <OrderDetail
          id={openId}
          suppliers={suppliers}
          catalog={catalog}
          onClose={() => setOpenId(null)}
          onChanged={list.reload}
        />
      )}
    </>
  );
}

type LineDraft = { productId: string; quantity: string };

function OrderForm({ suppliers, catalog, onClose, onSaved }: { suppliers: Suppliers; catalog: Catalog; onClose: () => void; onSaved: (o: PurchaseOrder) => void }) {
  const [lines, setLines] = useState<LineDraft[]>([{ productId: "", quantity: "" }]);
  const [error, setError] = useState<string>();
  const [busy, setBusy] = useState(false);

  const setLine = (i: number, patch: Partial<LineDraft>) => setLines(lines.map((l, j) => (j === i ? { ...l, ...patch } : l)));

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    const form = new FormData(event.currentTarget);
    setBusy(true);
    setError(undefined);
    try {
      onSaved(
        await api.post<PurchaseOrder>("/api/purchase-orders", {
          supplierId: form.get("supplierId"),
          notes: form.get("notes"),
          lines: lines.map((l) => ({ productId: l.productId, quantity: Number(l.quantity) })),
        })
      );
    } catch (e) {
      setError((e as ApiError).message);
      setBusy(false);
    }
  }

  return (
    <Modal title="New purchase order" onClose={onClose} wide>
      <form onSubmit={submit} className="form">
        <label>
          Supplier
          <select name="supplierId" required defaultValue="">
            <option value="">Choose a supplier…</option>
            {suppliers.suppliers
              .filter((s) => s.isActive)
              .map((s) => (
                <option key={s.id} value={s.id}>
                  {s.name}
                </option>
              ))}
          </select>
        </label>

        <fieldset className="form" style={{ border: 0, padding: 0, margin: 0 }}>
          <legend style={{ fontWeight: 500, marginBottom: 4 }}>Lines</legend>
          {lines.map((line, i) => (
            <div className="line-row" key={i}>
              <select
                value={line.productId}
                required
                aria-label={`Line ${i + 1} product`}
                onChange={(e) => setLine(i, { productId: e.target.value })}
              >
                <option value="">Choose a product…</option>
                {catalog.products
                  .filter((p) => p.id === line.productId || !lines.some((l) => l.productId === p.id))
                  .map((p) => (
                    <option key={p.id} value={p.id}>
                      {p.sku} – {p.name}
                    </option>
                  ))}
              </select>
              <input
                type="number"
                min="1"
                max="1000000"
                step="1"
                required
                placeholder="Quantity"
                aria-label={`Line ${i + 1} quantity`}
                value={line.quantity}
                onChange={(e) => setLine(i, { quantity: e.target.value })}
              />
              <button type="button" className="ghost" aria-label={`Remove line ${i + 1}`} disabled={lines.length === 1} onClick={() => setLines(lines.filter((_, j) => j !== i))}>
                Remove
              </button>
            </div>
          ))}
          <div>
            <button type="button" disabled={lines.length >= 100} onClick={() => setLines([...lines, { productId: "", quantity: "" }])}>
              Add line
            </button>
          </div>
        </fieldset>

        <label>
          Notes <small className="muted">(optional)</small>
          <textarea name="notes" maxLength={1000} rows={2} />
        </label>
        <FormError message={error} />
        <div className="form-actions">
          <button type="button" onClick={onClose}>
            Cancel
          </button>
          <button type="submit" className="primary" disabled={busy}>
            {busy ? "Saving…" : "Create draft"}
          </button>
        </div>
      </form>
    </Modal>
  );
}

type OrderDetails = PurchaseOrder & { receipts: GoodsReceipt[] };

function OrderDetail({
  id,
  suppliers,
  catalog,
  onClose,
  onChanged,
}: {
  id: string;
  suppliers: Suppliers;
  catalog: Catalog;
  onClose: () => void;
  onChanged: () => void;
}) {
  const user = useUser();
  const order = useApi<OrderDetails>(`/api/purchase-orders/${id}`);
  const [receiving, setReceiving] = useState(false);
  const [error, setError] = useState<string>();
  const [busy, setBusy] = useState(false);

  async function act(action: "submit" | "approve" | "cancel") {
    if (action === "cancel" && !confirm("Cancel this purchase order? It stays in the history.")) return;
    setBusy(true);
    setError(undefined);
    try {
      await api.post(`/api/purchase-orders/${id}/${action}`);
      order.reload();
      onChanged();
    } catch (e) {
      setError((e as ApiError).message);
    }
    setBusy(false);
  }

  const o = order.data;
  const status = o?.status;
  const canReceive = user?.canOperate && (status === "Approved" || status === "PartiallyReceived");

  return (
    <Modal title={`Purchase order ${shortId(id)}`} onClose={onClose} wide>
      {!o ? (
        <DataTable columns={[]} rows={[]} rowKey={() => ""} loading={order.loading} error={order.error} onRetry={order.reload} />
      ) : (
        <>
          <dl className="facts">
            <div>
              <dt>Supplier</dt>
              <dd>{suppliers.name(o.supplierId)}</dd>
            </div>
            <div>
              <dt>Status</dt>
              <dd>
                <span className={`tag ${STATUS[o.status].tag}`}>{STATUS[o.status].label}</span>
              </dd>
            </div>
            <div>
              <dt>Created</dt>
              <dd>
                {when(o.createdAt)} by {o.createdBy ?? "—"}
              </dd>
            </div>
            {o.approvedAt && (
              <div>
                <dt>Approved</dt>
                <dd>
                  {when(o.approvedAt)} by {o.approvedBy ?? "—"}
                </dd>
              </div>
            )}
            {o.notes && (
              <div>
                <dt>Notes</dt>
                <dd>{o.notes}</dd>
              </div>
            )}
          </dl>

          <div className="row-actions">
            {status === "Draft" && user?.canOperate && (
              <button className="primary" disabled={busy} onClick={() => act("submit")}>
                Submit
              </button>
            )}
            {status === "Submitted" && user?.isManager && (
              <button className="primary" disabled={busy} onClick={() => act("approve")}>
                Approve
              </button>
            )}
            {canReceive && (
              <button className="primary" onClick={() => setReceiving(true)}>
                Receive goods
              </button>
            )}
            {(status === "Draft" || status === "Submitted" || status === "Approved") && user?.isManager && (
              <button className="danger" disabled={busy} onClick={() => act("cancel")}>
                Cancel order
              </button>
            )}
          </div>
          <FormError message={error} />

          <section>
            <h2>Lines</h2>
            <DataTable
              columns={[
                { header: "#", cell: (l) => l.lineNo },
                { header: "Product", cell: (l) => catalog.name(l.productId) },
                { header: "Ordered", align: "right", cell: (l) => l.quantityOrdered },
                { header: "Received", align: "right", cell: (l) => l.quantityReceived },
              ]}
              rows={o.lines}
              rowKey={(l) => l.id}
            />
          </section>

          <section>
            <h2>Receiving history</h2>
            <DataTable
              columns={[
                { header: "Received", cell: (r: GoodsReceipt) => when(r.receivedAt) },
                { header: "By", cell: (r: GoodsReceipt) => r.receivedBy ?? "—" },
                { header: "Location", cell: (r: GoodsReceipt) => <span className="bin">{r.location}</span> },
                { header: "Reference", cell: (r: GoodsReceipt) => r.reference ?? "—" },
                { header: "Items", cell: (r: GoodsReceipt) => r.lines.map((l) => `${l.quantity} × ${catalog.name(l.productId)}`).join(", ") },
                {
                  header: "Status",
                  cell: (r: GoodsReceipt) => (
                    <span className={`tag ${RECEIPT_TAG[r.status]}`} title={r.lastError ?? undefined}>
                      {r.status === "Applied" ? "In stock" : r.status}
                    </span>
                  ),
                },
              ]}
              rows={o.receipts}
              rowKey={(r) => r.id}
              empty="Nothing received yet."
            />
            {o.receipts.some((r) => r.status !== "Applied") && (
              <p className="banner error" role="status" style={{ marginTop: 8 }}>
                A receipt has not reached inventory yet. Its stock is not counted until it is retried successfully. Hover its status for the reason.
              </p>
            )}
          </section>

          {receiving && (
            <ReceiveForm
              order={o}
              catalog={catalog}
              onClose={() => setReceiving(false)}
              onDone={() => {
                setReceiving(false);
                order.reload();
                onChanged();
              }}
            />
          )}
        </>
      )}
    </Modal>
  );
}

/**
 * One idempotency key per opened form. If the stock update fails, pressing the button again
 * resends the same key, so Procurement resumes that receipt instead of creating a second one.
 */
function ReceiveForm({ order, catalog, onClose, onDone }: { order: OrderDetails; catalog: Catalog; onClose: () => void; onDone: () => void }) {
  const [idempotencyKey] = useState(newKey);
  const [error, setError] = useState<string>();
  const [busy, setBusy] = useState(false);
  // Locked once a receipt exists on the server (its stock update failed): a retry must send the same thing.
  const [locked, setLocked] = useState(false);
  const [location, setLocation] = useState("");
  const open = order.lines.filter((l) => l.quantityReceived < l.quantityOrdered);

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    const form = new FormData(event.currentTarget);
    const lines = open
      .map((l) => ({ productId: l.productId, quantity: Number(form.get(l.id) || 0) }))
      .filter((l) => l.quantity > 0);
    if (!lines.length) return setError("Enter a quantity for at least one line.");

    setBusy(true);
    setError(undefined);
    try {
      await api.post(
        `/api/purchase-orders/${order.id}/receipts`,
        { location, reference: form.get("reference"), lines },
        { "Idempotency-Key": idempotencyKey }
      );
      onDone();
    } catch (e) {
      const err = e as ApiError;
      setError(err.message);
      if (err.code.startsWith("inventory_")) setLocked(true);
      setBusy(false);
    }
  }

  return (
    <Modal title="Receive goods" onClose={onClose}>
      <form onSubmit={submit} className="form">
        <div className="two">
          <label>
            Location
            <LocationSelect name="location" required value={location} onChange={setLocation} disabled={locked} />
          </label>
          <label>
            Delivery note <small className="muted">(optional)</small>
            <input name="reference" maxLength={100} readOnly={locked} />
          </label>
        </div>
        {open.map((l) => (
          <label key={l.id}>
            {catalog.name(l.productId)} <small className="muted">({l.quantityOrdered - l.quantityReceived} still expected)</small>
            <input name={l.id} type="number" min="0" max={l.quantityOrdered - l.quantityReceived} step="1" defaultValue={l.quantityOrdered - l.quantityReceived} readOnly={locked} />
          </label>
        ))}
        <FormError message={error} />
        <div className="form-actions">
          <button type="button" onClick={onClose}>
            Close
          </button>
          <button type="submit" className="primary" disabled={busy}>
            {busy ? "Saving…" : locked ? "Retry" : "Receive"}
          </button>
        </div>
      </form>
    </Modal>
  );
}
