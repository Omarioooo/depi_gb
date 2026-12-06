import { useState, type FormEvent } from "react";
import { useSearchParams } from "react-router-dom";
import { api, query, useApi, type ApiError, type Page, type Supplier } from "../api";
import { useUser } from "../auth";
import { DataTable, type Column } from "../components/DataTable";
import { FormError, Modal } from "../components/Modal";
import { ProductSelect, useProducts } from "./Inventory";

export function Suppliers() {
  const user = useUser();
  const [params, setParams] = useSearchParams();
  const [editing, setEditing] = useState<Supplier | "new" | null>(null);
  const [linking, setLinking] = useState<Supplier | null>(null);
  const [notice, setNotice] = useState<string>();
  const get = (key: string) => params.get(key) ?? "";
  const page = Number(params.get("page") ?? 1);

  const list = useApi<Page<Supplier>>(
    "/api/suppliers" +
      query({
        search: get("search"),
        isActive: get("status") === "" ? undefined : get("status") === "active",
        page,
        pageSize: 20,
      })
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

  async function deactivate(supplier: Supplier) {
    if (!confirm(`Deactivate ${supplier.name}? Existing purchase orders keep referring to it.`)) return;
    try {
      await api.del(`/api/suppliers/${supplier.id}`);
      setNotice(`${supplier.name} was deactivated.`);
      list.reload();
    } catch (e) {
      setNotice((e as ApiError).message);
    }
  }

  const columns: Column<Supplier>[] = [
    { header: "Name", cell: (s) => s.name },
    { header: "Contact", cell: (s) => s.contactName ?? <span className="muted">—</span> },
    { header: "Email", cell: (s) => (s.email ? <a href={`mailto:${s.email}`}>{s.email}</a> : <span className="muted">—</span>) },
    { header: "Phone", cell: (s) => s.phone ?? <span className="muted">—</span> },
    { header: "Status", cell: (s) => <span className={`tag ${s.isActive ? "ok" : "off"}`}>{s.isActive ? "Active" : "Inactive"}</span> },
    {
      header: "",
      align: "right",
      cell: (s) => (
        <span className="row-actions">
          <button onClick={() => setLinking(s)}>Products</button>
          {user?.isManager && <button onClick={() => setEditing(s)}>Edit</button>}
          {user?.isManager && s.isActive && (
            <button className="danger" onClick={() => deactivate(s)}>
              Deactivate
            </button>
          )}
        </span>
      ),
    },
  ];

  return (
    <>
      <div className="page-head">
        <h1>Suppliers</h1>
        {user?.isManager && (
          <button className="primary" onClick={() => setEditing("new")}>
            New supplier
          </button>
        )}
      </div>

      {notice && (
        <p className="banner" role="status">
          {notice}
        </p>
      )}

      <form className="filters" onSubmit={search} key={params.toString()}>
        <input name="search" placeholder="Name, contact or email" defaultValue={get("search")} aria-label="Search suppliers" style={{ width: 220 }} />
        <select name="status" defaultValue={get("status")} aria-label="Status">
          <option value="">Any status</option>
          <option value="active">Active</option>
          <option value="inactive">Inactive</option>
        </select>
        <button type="submit">Search</button>
      </form>

      <DataTable
        columns={columns}
        rows={list.data?.items}
        rowKey={(s) => s.id}
        loading={list.loading}
        error={list.error}
        onRetry={list.reload}
        empty="No suppliers match these filters."
        page={list.data && { ...list.data, onPage: goTo }}
      />

      {editing && (
        <SupplierForm
          supplier={editing === "new" ? undefined : editing}
          onClose={() => setEditing(null)}
          onSaved={(s) => {
            setEditing(null);
            setNotice(`${s.name} was saved.`);
            list.reload();
          }}
        />
      )}
      {linking && <SupplierProducts supplier={linking} canEdit={!!user?.isManager} onClose={() => setLinking(null)} />}
    </>
  );
}

function SupplierForm({ supplier, onClose, onSaved }: { supplier?: Supplier; onClose: () => void; onSaved: (s: Supplier) => void }) {
  const [error, setError] = useState<string>();
  const [busy, setBusy] = useState(false);

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    const body = Object.fromEntries(new FormData(event.currentTarget));
    setBusy(true);
    setError(undefined);
    try {
      onSaved(supplier ? await api.put<Supplier>(`/api/suppliers/${supplier.id}`, body) : await api.post<Supplier>("/api/suppliers", body));
    } catch (e) {
      setError((e as ApiError).message);
      setBusy(false);
    }
  }

  return (
    <Modal title={supplier ? `Edit ${supplier.name}` : "New supplier"} onClose={onClose}>
      <form onSubmit={submit} className="form">
        <label>
          Name
          <input name="name" required maxLength={200} defaultValue={supplier?.name} />
        </label>
        <label>
          Contact person <small className="muted">(optional)</small>
          <input name="contactName" maxLength={200} defaultValue={supplier?.contactName ?? ""} />
        </label>
        <div className="two">
          <label>
            Email <small className="muted">(optional)</small>
            <input name="email" type="email" maxLength={254} defaultValue={supplier?.email ?? ""} />
          </label>
          <label>
            Phone <small className="muted">(optional)</small>
            <input name="phone" type="tel" maxLength={40} pattern={"[0-9 \\+\\(\\)\\-]*"} title="Digits, spaces and + - ( ) only" defaultValue={supplier?.phone ?? ""} />
          </label>
        </div>
        <label>
          Address <small className="muted">(optional)</small>
          <textarea name="address" maxLength={500} rows={2} defaultValue={supplier?.address ?? ""} />
        </label>
        <FormError message={error} />
        <div className="form-actions">
          <button type="button" onClick={onClose}>
            Cancel
          </button>
          <button type="submit" className="primary" disabled={busy}>
            {busy ? "Saving…" : "Save"}
          </button>
        </div>
      </form>
    </Modal>
  );
}

/** The products this supplier sells. Managers can add and remove them. */
function SupplierProducts({ supplier, canEdit, onClose }: { supplier: Supplier; canEdit: boolean; onClose: () => void }) {
  const links = useApi<string[]>(`/api/suppliers/${supplier.id}/products`);
  const catalog = useProducts();
  const [error, setError] = useState<string>();
  const [busy, setBusy] = useState(false);

  async function change(method: "put" | "del", productId: string) {
    setBusy(true);
    setError(undefined);
    try {
      await (method === "put" ? api.put(`/api/suppliers/${supplier.id}/products/${productId}`, undefined) : api.del(`/api/suppliers/${supplier.id}/products/${productId}`));
      links.reload();
    } catch (e) {
      setError((e as ApiError).message);
    }
    setBusy(false);
  }

  function add(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    const productId = String(new FormData(event.currentTarget).get("productId") ?? "");
    if (productId) change("put", productId).then(() => (event.target as HTMLFormElement).reset());
  }

  return (
    <Modal title={`Products from ${supplier.name}`} onClose={onClose}>
      <DataTable
        columns={[
          { header: "Product", cell: (id: string) => catalog.name(id) },
          ...(canEdit
            ? [{ header: "", align: "right" as const, cell: (id: string) => <button className="danger" disabled={busy} onClick={() => change("del", id)}>Remove</button> }]
            : []),
        ]}
        rows={links.data}
        rowKey={(id) => id}
        loading={links.loading}
        error={links.error}
        onRetry={links.reload}
        empty="No products linked yet."
      />
      {canEdit && supplier.isActive && (
        <form className="filters" onSubmit={add} style={{ marginTop: 12 }}>
          <ProductSelect products={catalog.products.filter((p) => !links.data?.includes(p.id))} required />
          <button type="submit" className="primary" disabled={busy}>
            Add product
          </button>
        </form>
      )}
      <FormError message={error} />
    </Modal>
  );
}
