import { useCallback, useEffect, useState } from "react";
import { session } from "./auth";

/** Every failed call becomes one of these, whichever service produced the error. */
export class ApiError extends Error {
  constructor(public status: number, public code: string, message: string) {
    super(message);
  }
}

type Refresh = "refreshed" | "rejected" | "unavailable";
let refreshing: Promise<Refresh> | null = null;

/** Exchanges the refresh token once for all calls that failed with 401 at the same time. */
function refreshOnce(): Promise<Refresh> {
  refreshing ??= (async (): Promise<Refresh> => {
    const refreshToken = session.get()?.refreshToken;
    if (!refreshToken) return "rejected";
    try {
      const body = await send("/api/auth/refresh-token", { method: "POST", body: { refreshToken } }, false);
      session.set(body.data);
      return "refreshed";
    } catch (e) {
      // Only an invalid or expired refresh token ends the session; an outage should not sign the user out.
      const status = (e as ApiError).status;
      return status >= 400 && status < 500 ? "rejected" : "unavailable";
    }
  })().finally(() => (refreshing = null));
  return refreshing;
}

type Options = { method?: string; body?: unknown; headers?: Record<string, string>; raw?: boolean };

async function send(path: string, options: Options, retry: boolean): Promise<any> {
  const token = session.get()?.accessToken;
  let response: Response;
  try {
    response = await fetch(path, {
      method: options.method ?? "GET",
      headers: {
        ...(options.body !== undefined ? { "Content-Type": "application/json" } : {}),
        ...(token ? { Authorization: `Bearer ${token}` } : {}),
        ...options.headers,
      },
      body: options.body !== undefined ? JSON.stringify(options.body) : undefined,
    });
  } catch {
    throw new ApiError(0, "network_error", "Cannot reach the server. Check your connection and try again.");
  }

  if (response.status === 401 && retry && session.get()) {
    const refresh = await refreshOnce();
    if (refresh === "refreshed") return send(path, options, false);
    if (refresh === "rejected") session.clear();
    else throw new ApiError(503, "auth_unavailable", "Your session could not be renewed right now. Try again shortly.");
  }

  if (response.ok && options.raw) return response;
  const text = await response.text();
  let body: any = null;
  try {
    body = text ? JSON.parse(text) : null;
  } catch {
    // A proxy error page (HTML) instead of JSON: fall back to the status-based message.
  }
  if (response.ok) return body;

  // Product/Inventory/gateway send {code, message}; the auth service sends {message, errors[]}.
  const message =
    [body?.message, ...(body?.errors ?? [])].filter(Boolean).join(" ") || defaultMessage(response.status);
  throw new ApiError(response.status, body?.code ?? String(response.status), message);
}

function defaultMessage(status: number) {
  if (status === 403) return "You do not have permission to do this.";
  if (status === 404) return "Not found.";
  if (status >= 500) return "The service is temporarily unavailable. Try again shortly.";
  return "The request failed.";
}

export const api = {
  get: <T>(path: string) => send(path, {}, true) as Promise<T>,
  post: <T>(path: string, body?: unknown, headers?: Record<string, string>) =>
    send(path, { method: "POST", body, headers }, true) as Promise<T>,
  put: <T>(path: string, body: unknown) => send(path, { method: "PUT", body }, true) as Promise<T>,
  del: (path: string) => send(path, { method: "DELETE" }, true),
  /** Saves a file response (such as a CSV report) under the name the server gives it. */
  download: async (path: string) => {
    const response: Response = await send(path, { raw: true }, true);
    const name = /filename="?([^";]+)/.exec(response.headers.get("Content-Disposition") ?? "")?.[1] ?? "report.csv";
    const link = document.createElement("a");
    link.href = URL.createObjectURL(await response.blob());
    link.download = name;
    link.click();
    URL.revokeObjectURL(link.href);
  },
};

/** Builds a query string, skipping empty values. */
export function query(params: Record<string, string | number | boolean | undefined | null>) {
  const search = new URLSearchParams();
  for (const [key, value] of Object.entries(params))
    if (value !== undefined && value !== null && value !== "") search.set(key, String(value));
  const text = search.toString();
  return text ? `?${text}` : "";
}

/** Loads a GET path and reloads whenever the path changes. Pass null to skip loading. */
export function useApi<T>(path: string | null) {
  const [state, setState] = useState<{ data?: T; error?: ApiError; loading: boolean }>({ loading: !!path });
  const [version, setVersion] = useState(0);

  useEffect(() => {
    if (!path) return;
    let cancelled = false;
    setState((s) => ({ data: s.data, loading: true }));
    api
      .get<T>(path)
      .then((data) => !cancelled && setState({ data, loading: false }))
      .catch((error: ApiError) => !cancelled && setState({ error, loading: false }));
    return () => {
      cancelled = true;
    };
  }, [path, version]);

  const reload = useCallback(() => setVersion((v) => v + 1), []);
  return { ...state, reload };
}

/** One date format everywhere: day and time to the minute, in the user's locale. */
export const when = (iso: string) => new Date(iso).toLocaleString(undefined, { dateStyle: "medium", timeStyle: "short" });

export type Page<T> = { items: T[]; page: number; pageSize: number; totalCount: number };

export type Product = {
  id: string;
  sku: string;
  name: string;
  category: string;
  unitOfMeasure: string;
  description: string | null;
  isActive: boolean;
  createdBy: string | null;
  updatedBy: string | null;
  createdAt: string;
  updatedAt: string;
};

export type StockItem = {
  id: string;
  productId: string;
  location: string;
  quantity: number;
  threshold: number;
  updatedAt: string;
};

export type StorageLocation = { id: string; code: string; createdAt: string };

export type StockMovement = {
  id: string;
  productId: string;
  location: string;
  type: "In" | "Out" | "Adjustment" | "TransferOut" | "TransferIn";
  quantity: number;
  quantityAfter: number;
  reason: string | null;
  reference: string | null;
  performedBy: string | null;
  operationId: string;
  occurredAt: string;
};

export type Supplier = {
  id: string;
  name: string;
  contactName: string | null;
  email: string | null;
  phone: string | null;
  address: string | null;
  isActive: boolean;
  createdBy: string | null;
  updatedBy: string | null;
  createdAt: string;
  updatedAt: string;
};

export type OrderStatus = "Draft" | "Submitted" | "Approved" | "PartiallyReceived" | "Completed" | "Cancelled";

export type PurchaseOrder = {
  id: string;
  supplierId: string;
  status: OrderStatus;
  notes: string | null;
  createdBy: string | null;
  createdAt: string;
  updatedAt: string;
  approvedBy: string | null;
  approvedAt: string | null;
  lines: { id: string; lineNo: number; productId: string; quantityOrdered: number; quantityReceived: number }[];
};

export type GoodsReceipt = {
  id: string;
  receiptKey: string;
  location: string;
  reference: string | null;
  receivedBy: string | null;
  receivedAt: string;
  status: "Pending" | "Applied" | "Failed";
  lastError: string | null;
  lines: { id: string; orderLineId: string; productId: string; quantity: number; applied: boolean }[];
};
