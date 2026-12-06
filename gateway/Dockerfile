# Build context is the repository root, so the dashboard source is available:
#   docker build -f gateway/Dockerfile .
FROM node:20-alpine AS build
WORKDIR /app
COPY frontend/package.json frontend/package-lock.json ./
RUN npm ci
COPY frontend/ .
RUN npm run build

# Unprivileged nginx listens on 8080 and runs as a non-root user.
FROM nginxinc/nginx-unprivileged:1.27-alpine
# The image's entrypoint fills ${VAR}s in templates/ into conf.d/ at start, leaving nginx's own $variables alone.
COPY gateway/nginx.conf /etc/nginx/templates/default.conf.template
# Docker's embedded DNS, short service names and no trusted proxy; Kubernetes overrides all three.
ENV NGINX_RESOLVER=127.0.0.11 UPSTREAM_SUFFIX="" TRUSTED_PROXY_CIDR=127.0.0.1/32
COPY --from=build /app/dist /usr/share/nginx/html
EXPOSE 8080
HEALTHCHECK --interval=30s --timeout=3s CMD wget -qO- http://127.0.0.1:8080/health || exit 1
