import { NavLink, Outlet, useNavigate } from "react-router-dom";
import { api } from "../api";
import { session, useUser } from "../auth";

const links = [
  ["/", "Dashboard"],
  ["/products", "Products"],
  ["/inventory", "Inventory"],
  ["/suppliers", "Suppliers"],
  ["/procurement", "Procurement"],
  ["/alerts", "Alerts"],
  ["/reports", "Reports"],
] as const;

export function Layout() {
  const user = useUser();
  const navigate = useNavigate();

  async function logout() {
    const refreshToken = session.get()?.refreshToken;
    // Ending the Keycloak session is best effort; the local session ends either way.
    if (refreshToken) await api.post("/api/auth/logout", { refreshToken }).catch(() => {});
    session.clear();
    navigate("/login");
  }

  return (
    <div className="shell">
      <aside className="sidebar">
        <div className="brand">Warehouse</div>
        <nav>
          {links.map(([to, label]) => (
            <NavLink key={to} to={to} end={to === "/"}>
              {label}
            </NavLink>
          ))}
        </nav>
      </aside>
      <div className="main">
        <header className="topbar">
          {/* Notifications are not connected yet: the bell shows no count until the Notification service exists. */}
          <NavLink to="/alerts" className="bell" title="Alerts (not connected yet)" aria-label="Alerts">
            <svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2" aria-hidden="true">
              <path d="M6 8a6 6 0 0 1 12 0c0 7 3 9 3 9H3s3-2 3-9" />
              <path d="M10.3 21a1.94 1.94 0 0 0 3.4 0" />
            </svg>
          </NavLink>
          <span className="who">
            {user?.username}
            <small>{user?.roles.filter((r) => ["manager", "staff", "system_administrator"].includes(r)).join(", ") || "no role"}</small>
          </span>
          <button className="ghost" onClick={logout}>
            Sign out
          </button>
        </header>
        <main className="content">
          <Outlet />
        </main>
      </div>
    </div>
  );
}
