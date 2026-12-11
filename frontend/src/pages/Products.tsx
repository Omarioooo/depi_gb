import { useState, type FormEvent } from "react";
import { useSearchParams } from "react-router-dom";
import { api, query, useApi, when, type ApiError, type Page, type Product } from "../api";
import { useUser } from "../auth";
import { DataTable, type Column } from "../components/DataTable";
import { Icon } from "../components/Icon";
import { FormError, Modal } from "../components/Modal";
import { Badge, PageHeader, SearchInput, useConfirm, useToast } from "../components/ui";

const SORTS = { name: "Name", sku: "SKU", category: "Category", updatedAt: "Last updated" };

export function Products() {
  const user = useUser();
  const [params, setParams] = useSearchParams();
  const [editing, setEditing] = useState<Product | "new" | null>(null);
  const toast = useToast();
  const confirm = useConfirm();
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
    const ok = await confirm({
      title: "Deactivate product?",
      message: `${product.sku} – ${product.name} will no longer be offered for new stock or orders. Its stock history is kept.`,
      confirmLabel: "Deactivate",
    });
    if (!ok) return;
    try {
      await api.del(`/api/products/${product.id}`);
      toast.success(`${product.sku} was deactivated.`);
      list.reload();
    } catch (e) {
      toast.error((e as ApiError).message);
    }
  }

  const columns: Column<Product>[] = [
    { header: "Product", className: "wrap", cell: (p) => (
        <>
          <strong>{p.name}</strong>
          <span className="sub"><code>{p.sku}</code>{p.description ? ` · ${p.description.slice(0, 60)}${p.description.length > 60 ? "…" : ""}` : ""}</span>
        </>
      ) },
    { header: "Category", cell: (p) => p.category },
    { header: "Unit", cell: (p) => p.unitOfMeasure },
    { header: "Status", cell: (p) => <Badge tone={p.isActive ? "ok" : "off"}>{p.isActive ? "Active" : "Inactive"}</Badge> },
    { header: "Updated", cell: (p) => <span title={p.updatedBy ?? undefined}>{when(p.updatedAt)}</span> },
  ];
  if (user?.isManager)
    columns.push({
      header: "",
      align: "right",
      cell: (p) => (
        <span className="row-actions">
          <button className="sm" onClick={() => setEditing(p)}>
            <Icon name="edit" size={14} /> Edit
          </button>
          {p.isActive && (
            <button className="sm danger" onClick={() => deactivate(p)}>
              Deactivate
            </button>
          )}
        </span>
      ),
    });

  return (
    <>
      <PageHeader title="Products" description="The catalog of items you stock, buy and sell.">
        {user?.isManager && (
          <button className="primary" onClick={() => setEditing("new")}>
            <Icon name="plus" size={16} /> New product
          </button>
        )}
      </PageHeader>

      <form className="filters" onSubmit={search} key={params.toString()}>
        <SearchInput name="name" placeholder="Search by name" defaultValue={get("name")} label="Name" />
        <input name="sku" placeholder="SKU" defaultValue={get("sku")} aria-label="SKU" />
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
        <button type="submit" className="primary">Apply</button>
        {params.size > 0 && (
          <button type="button" className="ghost" onClick={() => setParams({})}>
            Clear
          </button>
        )}
      </form>

      <DataTable
        columns={columns}
        rows={list.data?.items}
        rowKey={(p) => p.id}
        loading={list.loading}
        error={list.error}
        onRetry={list.reload}
        empty={params.size ? "No products match these filters" : "No products yet"}
        emptyAction={user?.isManager && !params.size ? <button className="primary" onClick={() => setEditing("new")}>Add the first product</button> : undefined}
        page={list.data && { ...list.data, onPage: goTo }}
      />

      {editing && (
        <ProductForm
          product={editing === "new" ? undefined : editing}
          onClose={() => setEditing(null)}
          onSaved={(p) => {
            setEditing(null);
            toast.success(`${p.sku} was saved.`);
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
          <input name="sku" required maxLength={64} defaultValue={product?.sku} placeholder="e.g. BLT-M8-50" />
          <span className="form-hint">A unique code printed on labels and orders.</span>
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
          Description <small className="muted">(optional)</small>
          <textarea name="description" maxLength={2000} rows={3} placeholder="Size, material or anything staff should know" defaultValue={product?.description ?? ""} />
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
