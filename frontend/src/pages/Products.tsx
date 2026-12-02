import { useState, type FormEvent } from "react";
import { useSearchParams } from "react-router-dom";
import { api, query, useApi, type ApiError, type Page, type Product } from "../api";
import { useUser } from "../auth";
import { DataTable, type Column } from "../components/DataTable";
import { FormError, Modal } from "../components/Modal";

const SORTS = { name: "Name", sku: "SKU", category: "Category", updatedAt: "Last updated" };

export function Products() {
  const user = useUser();
  const [params, setParams] = useSearchParams();
  const [editing, setEditing] = useState<Product | "new" | null>(null);
  const [notice, setNotice] = useState<string>();
  const get = (key: string) => params.get(key) ?? "";
  const page = Number(params.get("page") ?? 1);

  const list = useApi<Page<Product>>(
    "/api/products" +
      query({
        sku: get("sku"),
        name: get("name"),
        category: get("category"),
        isActive: get("status") === "" ? undefined : get("status") === "active",
        sort: get("sort"),
        desc: get("desc") === "true" || undefined,
        page,
        pageSize: 20,
      })
  );

  function search(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    const form = new FormData(event.currentTarget);
    const next = new URLSearchParams();
    for (const [key, value] of form) if (value) next.set(key, String(value));
    setParams(next);
  }

  function goTo(p: number) {
    params.set("page", String(p));
    setParams(params);
  }

  async function deactivate(product: Product) {
    if (!confirm(`Deactivate ${product.sku} – ${product.name}? Its stock history is kept.`)) return;
    try {
      await api.del(`/api/products/${product.id}`);
      setNotice(`${product.sku} was deactivated.`);
      list.reload();
    } catch (e) {
      setNotice((e as ApiError).message);
    }
  }

  const columns: Column<Product>[] = [
    { header: "SKU", cell: (p) => <code>{p.sku}</code> },
    { header: "Name", cell: (p) => p.name },
    { header: "Category", cell: (p) => p.category },
    { header: "Unit", cell: (p) => p.unitOfMeasure },
    { header: "Status", cell: (p) => <span className={`tag ${p.isActive ? "ok" : "off"}`}>{p.isActive ? "Active" : "Inactive"}</span> },
    { header: "Updated", cell: (p) => <span title={p.updatedBy ?? undefined}>{new Date(p.updatedAt).toLocaleString()}</span> },
  ];
  if (user?.isManager)
    columns.push({
      header: "",
      align: "right",
      cell: (p) => (
        <span className="row-actions">
          <button onClick={() => setEditing(p)}>Edit</button>
          {p.isActive && (
            <button className="danger" onClick={() => deactivate(p)}>
              Deactivate
            </button>
          )}
        </span>
      ),
    });

  return (
    <>
      <div className="page-head">
        <h1>Products</h1>
        {user?.isManager && (
          <button className="primary" onClick={() => setEditing("new")}>
            New product
          </button>
        )}
      </div>

      {notice && (
        <p className="banner" role="status">
          {notice}
        </p>
      )}

      <form className="filters" onSubmit={search} key={params.toString()}>
        <input name="sku" placeholder="SKU" defaultValue={get("sku")} aria-label="SKU" />
        <input name="name" placeholder="Name" defaultValue={get("name")} aria-label="Name" />
        <input name="category" placeholder="Category" defaultValue={get("category")} aria-label="Category" />
        <select name="status" defaultValue={get("status")} aria-label="Status">
          <option value="">Any status</option>
          <option value="active">Active</option>
          <option value="inactive">Inactive</option>
        </select>
        <select name="sort" defaultValue={get("sort")} aria-label="Sort by">
          {Object.entries(SORTS).map(([value, label]) => (
            <option key={value} value={value === "name" ? "" : value}>
              Sort: {label}
            </option>
          ))}
        </select>
        <select name="desc" defaultValue={get("desc")} aria-label="Sort direction">
          <option value="">Ascending</option>
          <option value="true">Descending</option>
        </select>
        <button type="submit">Search</button>
      </form>

      <DataTable
        columns={columns}
        rows={list.data?.items}
        rowKey={(p) => p.id}
        loading={list.loading}
        error={list.error}
        onRetry={list.reload}
        empty="No products match these filters."
        page={list.data && { ...list.data, onPage: goTo }}
      />

      {editing && (
        <ProductForm
          product={editing === "new" ? undefined : editing}
          onClose={() => setEditing(null)}
          onSaved={(p) => {
            setEditing(null);
            setNotice(`${p.sku} was saved.`);
            list.reload();
          }}
        />
      )}
    </>
  );
}

function ProductForm({ product, onClose, onSaved }: { product?: Product; onClose: () => void; onSaved: (p: Product) => void }) {
  const [error, setError] = useState<string>();
  const [busy, setBusy] = useState(false);

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    const body = Object.fromEntries(new FormData(event.currentTarget));
    setBusy(true);
    setError(undefined);
    try {
      onSaved(
        product
          ? await api.put<Product>(`/api/products/${product.id}`, body)
          : await api.post<Product>("/api/products", body)
      );
    } catch (e) {
      setError((e as ApiError).message);
      setBusy(false);
    }
  }

  return (
    <Modal title={product ? `Edit ${product.sku}` : "New product"} onClose={onClose}>
      <form onSubmit={submit} className="form">
        <label>
          SKU
          <input name="sku" required maxLength={64} defaultValue={product?.sku} />
        </label>
        <label>
          Name
          <input name="name" required maxLength={160} defaultValue={product?.name} />
        </label>
        <label>
          Category
          <input name="category" required maxLength={100} defaultValue={product?.category} />
        </label>
        <label>
          Unit of measure
          <input name="unitOfMeasure" required maxLength={40} placeholder="e.g. pcs, kg, box" defaultValue={product?.unitOfMeasure} />
        </label>
        <label>
          Description
          <textarea name="description" maxLength={2000} rows={3} defaultValue={product?.description ?? ""} />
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
