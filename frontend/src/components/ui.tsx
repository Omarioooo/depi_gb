import { createContext, useCallback, useContext, useEffect, useMemo, useRef, useState, type ReactNode } from "react";
import { Link } from "react-router-dom";
import { Icon, type IconName } from "./Icon";
import { Modal } from "./Modal";

/* ---------- Toasts ---------- */

type ToastKind = "success" | "error" | "info";
type ToastItem = { id: number; kind: ToastKind; message: string };
type ToastApi = { success: (m: string) => void; error: (m: string) => void; info: (m: string) => void };

const ToastContext = createContext<ToastApi>({ success() {}, error() {}, info() {} });
export const useToast = () => useContext(ToastContext);

const TOAST_ICON: Record<ToastKind, IconName> = { success: "check", error: "alert", info: "info" };

/** Hosts the toast stack and the confirm dialog; wrap the app once. */
export function FeedbackProvider({ children }: { children: ReactNode }) {
  const [toasts, setToasts] = useState<ToastItem[]>([]);
  const nextId = useRef(0);
  const [pending, setPending] = useState<{ options: ConfirmOptions; resolve: (ok: boolean) => void } | null>(null);

  const push = useCallback((kind: ToastKind, message: string) => {
    const id = ++nextId.current;
    setToasts((t) => [...t.slice(-3), { id, kind, message }]);
    setTimeout(() => setToasts((t) => t.filter((x) => x.id !== id)), kind === "error" ? 7000 : 4000);
  }, []);

  const toast = useMemo<ToastApi>(
    () => ({ success: (m) => push("success", m), error: (m) => push("error", m), info: (m) => push("info", m) }),
    [push]
  );
  const confirm = useCallback((options: ConfirmOptions) => new Promise<boolean>((resolve) => setPending({ options, resolve })), []);

  function settle(ok: boolean) {
    pending?.resolve(ok);
    setPending(null);
  }

  return (
    <ToastContext.Provider value={toast}>
      <ConfirmContext.Provider value={confirm}>
        {children}
        <div className="toasts" aria-live="polite">
          {toasts.map((t) => (
            <div key={t.id} className={`toast ${t.kind}`} role={t.kind === "error" ? "alert" : "status"}>
              <Icon name={TOAST_ICON[t.kind]} />
              <span>{t.message}</span>
              <button className="icon-btn" aria-label="Dismiss" onClick={() => setToasts((all) => all.filter((x) => x.id !== t.id))}>
                <Icon name="close" size={14} />
              </button>
            </div>
          ))}
        </div>
        {pending && (
          <Modal title={pending.options.title} onClose={() => settle(false)} small>
            <p className="confirm-text">{pending.options.message}</p>
            <div className="form-actions">
              <button type="button" onClick={() => settle(false)}>
                Keep it
              </button>
              <button type="button" className={pending.options.danger === false ? "primary" : "primary danger-solid"} autoFocus onClick={() => settle(true)}>
                {pending.options.confirmLabel}
              </button>
            </div>
          </Modal>
        )}
      </ConfirmContext.Provider>
    </ToastContext.Provider>
  );
}

/* ---------- Confirm dialog ---------- */

type ConfirmOptions = { title: string; message: string; confirmLabel: string; danger?: boolean };
const ConfirmContext = createContext<(o: ConfirmOptions) => Promise<boolean>>(() => Promise.resolve(false));
/** `if (!(await confirm({...}))) return;` replaces window.confirm. */
export const useConfirm = () => useContext(ConfirmContext);

/* ---------- Page header ---------- */

export function PageHeader({ title, description, children }: { title: string; description?: string; children?: ReactNode }) {
  return (
    <div className="page-head">
      <div>
        <h1>{title}</h1>
        {description && <p className="page-desc">{description}</p>}
      </div>
      {children && <div className="page-actions">{children}</div>}
    </div>
  );
}

/* ---------- Badge ---------- */

export type Tone = "ok" | "warn" | "bad" | "info" | "off";
export function Badge({ tone, children, title }: { tone: Tone; children: ReactNode; title?: string }) {
  return (
    <span className={`tag ${tone}`} title={title}>
      <span className="dot" aria-hidden="true" />
      {children}
    </span>
  );
}

/* ---------- Empty / error states ---------- */

export function EmptyState({ icon = "inbox", title, text, action }: { icon?: IconName; title: string; text?: string; action?: ReactNode }) {
  return (
    <div className="empty">
      <span className="empty-icon">
        <Icon name={icon} size={22} />
      </span>
      <strong>{title}</strong>
      {text && <p>{text}</p>}
      {action}
    </div>
  );
}

export function ErrorState({ message, onRetry }: { message: string; onRetry?: () => void }) {
  return (
    <div className="empty error" role="alert">
      <span className="empty-icon">
        <Icon name="alert" size={22} />
      </span>
      <strong>Something went wrong</strong>
      <p>{message}</p>
      {onRetry && (
        <button onClick={onRetry}>
          <Icon name="refresh" size={14} /> Try again
        </button>
      )}
    </div>
  );
}

export function Skeleton({ width, height = 14 }: { width?: number | string; height?: number }) {
  return <span className="skeleton" style={{ width: width ?? "100%", height }} aria-hidden="true" />;
}

/* ---------- Search box with a clear button ---------- */

export function SearchInput({ name, placeholder, defaultValue, label }: { name: string; placeholder: string; defaultValue?: string; label: string }) {
  return (
    <span className="search">
      <Icon name="search" size={15} />
      <input name={name} type="search" placeholder={placeholder} defaultValue={defaultValue} aria-label={label} />
    </span>
  );
}

/* ---------- Stat card ---------- */

export function StatCard({ label, value, hint, tone, icon, to }: { label: string; value?: number | string; hint?: string; tone?: Tone; icon: IconName; to?: string }) {
  const body = (
    <>
      <span className={`stat-icon ${tone ?? ""}`}>
        <Icon name={icon} size={18} />
      </span>
      <span className="stat-label">{label}</span>
      <strong>{value === undefined ? <Skeleton width={56} height={26} /> : typeof value === "number" ? value.toLocaleString() : value}</strong>
      {hint && <span className="stat-hint">{hint}</span>}
    </>
  );
  return to ? (
    <Link className="stat" to={to}>
      {body}
    </Link>
  ) : (
    <div className="stat">{body}</div>
  );
}

/** Calls `fn` when Escape is pressed or a click lands outside `ref`. */
export function useDismiss(ref: React.RefObject<HTMLElement | null>, active: boolean, fn: () => void) {
  useEffect(() => {
    if (!active) return;
    const onKey = (e: KeyboardEvent) => e.key === "Escape" && fn();
    const onClick = (e: MouseEvent) => ref.current && !ref.current.contains(e.target as Node) && fn();
    document.addEventListener("keydown", onKey);
    document.addEventListener("mousedown", onClick);
    return () => {
      document.removeEventListener("keydown", onKey);
      document.removeEventListener("mousedown", onClick);
    };
  }, [ref, active, fn]);
}
