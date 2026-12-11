import { useState, type FormEvent } from "react";
import { Navigate, useLocation, useNavigate } from "react-router-dom";
import { api, type ApiError } from "../api";
import { session, useUser } from "../auth";
import { Icon } from "../components/Icon";
import { FormError } from "../components/Modal";

export function Login() {
  const user = useUser();
  const navigate = useNavigate();
  const from = (useLocation().state as { from?: string } | null)?.from ?? "/";
  const [error, setError] = useState<string>();
  const [busy, setBusy] = useState(false);
  const [show, setShow] = useState(false);

  if (user) return <Navigate to={from} replace />;

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    const form = new FormData(event.currentTarget);
    setBusy(true);
    setError(undefined);
    try {
      const body = await api.post<{ data: { accessToken: string; refreshToken: string } }>("/api/auth/login", {
        username: form.get("username"),
        password: form.get("password"),
      });
      session.set(body.data);
      navigate(from, { replace: true });
    } catch (e) {
      const err = e as ApiError;
      setError(err.status === 401 || err.status === 400 ? "Incorrect username or password." : err.message);
    } finally {
      setBusy(false);
    }
  }

  return (
    <div className="login">
      <aside className="login-art">
        <div className="brand">
          <span className="brand-mark">
            <Icon name="warehouse" size={18} />
          </span>
          <span>Stockroom</span>
        </div>
        <div>
          <h2>Know what's on every shelf.</h2>
          <p>Track stock, receive purchase orders and catch shortages before they stop the line.</p>
          <ul>
            <li><Icon name="warehouse" /> Live stock levels by location</li>
            <li><Icon name="cart" /> Purchase orders from draft to receipt</li>
            <li><Icon name="bell" /> Low-stock alerts as they happen</li>
          </ul>
        </div>
        <small className="muted">DEPI Smart Inventory Management</small>
      </aside>
      <div className="login-form">
        <form onSubmit={submit} className="card">
          <div>
            <h1>Sign in</h1>
            <p>Use your company account to continue.</p>
          </div>
          <label>
            Username
            <input name="username" autoComplete="username" required autoFocus />
          </label>
          <label>
            Password
            <span className="pw">
              <input name="password" type={show ? "text" : "password"} autoComplete="current-password" required />
              <button type="button" onClick={() => setShow(!show)} aria-pressed={show}>
                {show ? "Hide" : "Show"}
              </button>
            </span>
          </label>
          <FormError message={error} />
          <button type="submit" className="primary" disabled={busy}>
            {busy ? "Signing in…" : "Sign in"}
          </button>
        </form>
      </div>
    </div>
  );
}
