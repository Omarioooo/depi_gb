import { useEffect, useRef, useState } from "react";
import { NavLink, Outlet, useLocation, useNavigate } from "react-router-dom";
import { api, useApi, type Page } from "../api";
import { session, useUser } from "../auth";
import { Icon, type IconName } from "./Icon";
import { useDismiss } from "./ui";

const groups: { label: string; links: { to: string; label: string; icon: IconName }[] }[] = [
  { label: "Overview", links: [{ to: "/", label: "Dashboard", icon: "dashboard" }] },
  {
    label: "Operations",
    links: [
      { to: "/inventory", label: "Inventory", icon: "warehouse" },
      { to: "/products", label: "Products", icon: "box" },
      { to: "/procurement", label: "Procurement", icon: "cart" },
      { to: "/suppliers", label: "Suppliers", icon: "truck" },
    ],
  },
  {
    label: "Insights",
    links: [
      { to: "/alerts", label: "Alerts", icon: "bell" },
      { to: "/reports", label: "Reports", icon: "chart" },
    ],
  },
];

const titles: Record<string, string> = Object.fromEntries(groups.flatMap((g) => g.links.map((l) => [l.to, l.label])));
const ROLE_LABEL: Record<string, string> = { manager: "Manager", staff: "Staff", system_administrator: "Administrator" };

export function Layout() {
  const user = useUser();
  const navigate = useNavigate();
  const { pathname } = useLocation();
  const [open, setOpen] = useState(false);
  const [menu, setMenu] = useState(false);
  const menuRef = useRef<HTMLDivElement>(null);
  const alerts = useApi<Page<unknown>>("/api/alerts?status=Active&pageSize=1");
  const activeAlerts = alerts.data?.totalCount ?? 0;

  useDismiss(menuRef, menu, () => setMenu(false));
  // Close the mobile drawer and refresh the alert count after every navigation.
  useEffect(() => {
    setOpen(false);
    setMenu(false);
    alerts.reload();
  }, [pathname]); // eslint-disable-line react-hooks/exhaustive-deps

  async function logout() {
    const refreshToken = session.get()?.refreshToken;
    // Ending the Keycloak session is best effort; the local session ends either way.
    if (refreshToken) await api.post("/api/auth/logout", { refreshToken }).catch(() => {});
    session.clear();
    navigate("/login");
  }

  const role = user?.roles.map((r) => ROLE_LABEL[r]).filter(Boolean).join(", ") || "No role";
  const title = titles["/" + pathname.split("/")[1]] ?? "Warehouse";

  return (
    <div className="shell">
      <a className="skip" href="#content">
        Skip to content
      </a>
      <aside className={`sidebar${open ? " open" : ""}`}>
        <div className="brand">
          <span className="brand-mark">
            <Icon name="warehouse" size={18} />
          </span>
          <span>
            Stockroom
            <small>Warehouse management</small>
          </span>
        </div>
        <nav aria-label="Main">
          {groups.map((g) => (
            <div key={g.label} className="nav-group">
              <span className="nav-label">{g.label}</span>
              {g.links.map((l) => (
                <NavLink key={l.to} to={l.to} end={l.to === "/"}>
                  <Icon name={l.icon} />
                  {l.label}
                  {l.to === "/alerts" && activeAlerts > 0 && <span className="count">{activeAlerts > 99 ? "99+" : activeAlerts}</span>}
                </NavLink>
              ))}
            </div>
          ))}
        </nav>
      </aside>
      {open && <div className="scrim" onClick={() => setOpen(false)} aria-hidden="true" />}

      <div className="main">
        <header className="topbar">
          <button className="icon-btn menu-btn" aria-label="Open navigation" onClick={() => setOpen(true)}>
            <Icon name="menu" />
          </button>
          <h2 className="topbar-title">{title}</h2>
          <div className="topbar-right">
            <NavLink to="/alerts" className="icon-btn bell" title="Alerts" aria-label={`Alerts${activeAlerts ? `, ${activeAlerts} active` : ""}`}>
              <Icon name="bell" />
              {activeAlerts > 0 && <span className="bell-dot" />}
            </NavLink>
            <div className="user-menu" ref={menuRef}>
              <button className="user-btn" aria-haspopup="menu" aria-expanded={menu} onClick={() => setMenu((m) => !m)}>
                <span className="avatar">{(user?.username ?? "?").slice(0, 1).toUpperCase()}</span>
                <span className="who">
                  {user?.username}
                  <small>{role}</small>
                </span>
              </button>
              {menu && (
                <div className="menu" role="menu">
                  <div className="menu-head">
                    <strong>{user?.username}</strong>
                    <small>{role}</small>
                  </div>
                  <button role="menuitem" onClick={logout}>
                    <Icon name="logout" size={16} /> Sign out
                  </button>
                </div>
              )}
            </div>
          </div>
        </header>
        <main className="content" id="content">
          <Outlet />
        </main>
      </div>
    </div>
  );
}
