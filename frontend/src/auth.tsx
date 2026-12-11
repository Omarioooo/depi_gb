//test for ci pipeline
import { createContext, useContext, useSyncExternalStore, type ReactNode } from "react";
import { Navigate, useLocation } from "react-router-dom";

type Tokens = { accessToken: string; refreshToken: string };
const KEY = "depi.session";
const listeners = new Set<() => void>();

// Tokens live in sessionStorage so they end with the browser tab.
export const session = {
  get(): Tokens | null {
    const raw = sessionStorage.getItem(KEY);
    return raw ? JSON.parse(raw) : null;
  },
  set(tokens: Tokens) {
    sessionStorage.setItem(KEY, JSON.stringify({ accessToken: tokens.accessToken, refreshToken: tokens.refreshToken }));
    listeners.forEach((l) => l());
  },
  clear() {
    sessionStorage.removeItem(KEY);
    listeners.forEach((l) => l());
  },
  subscribe(listener: () => void) {
    listeners.add(listener);
    return () => listeners.delete(listener);
  },
};

export type User = {
  username: string;
  roles: string[];
  isManager: boolean;
  /** Managers and staff may view inventory and perform stock operations. */
  canOperate: boolean;
};

/**
 * Reads the user from the access token. The UI only uses this to hide actions the user cannot
 * perform; the backend still checks every request (FR-UI-08).
 */
function userFrom(token: string | undefined): User | null {
  if (!token) return null;
  try {
    const payload = JSON.parse(atob(token.split(".")[1].replace(/-/g, "+").replace(/_/g, "/")));
    const roles: string[] = payload.realm_access?.roles ?? [];
    const isManager = roles.includes("manager");
    return {
      username: payload.preferred_username ?? "user",
      roles,
      isManager,
      canOperate: isManager || roles.includes("staff"),
    };
  } catch {
    return null;
  }
}

const AuthContext = createContext<User | null>(null);

export function AuthProvider({ children }: { children: ReactNode }) {
  const token = useSyncExternalStore(session.subscribe, () => session.get()?.accessToken);
  return <AuthContext.Provider value={userFrom(token)}>{children}</AuthContext.Provider>;
}

export const useUser = () => useContext(AuthContext);

export function RequireAuth({ children }: { children: ReactNode }) {
  const user = useUser();
  const location = useLocation();
  return user ? children : <Navigate to="/login" replace state={{ from: location.pathname }} />;
}
