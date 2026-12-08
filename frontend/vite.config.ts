import { defineConfig } from "vite";
import react from "@vitejs/plugin-react";

// In development the dashboard talks to the gateway through this proxy, so the browser sees
// one origin and no CORS setup is needed. In Docker, nginx.conf does the same job.
export default defineConfig({
  plugins: [react()],
  server: {
    port: 5173,
    proxy: { "/api": process.env.GATEWAY_URL ?? "http://localhost:5000" },
  },
});
