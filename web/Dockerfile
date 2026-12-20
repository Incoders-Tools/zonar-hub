# Zonar Hub web image. Build context: the web/ folder (Railway root directory `web`).
#   docker build -t zonar-hub-web web
# Serves the Angular browser build with nginx and proxies /api/ to the API over Railway private networking.

FROM node:22-alpine AS build
WORKDIR /src

COPY package.json package-lock.json ./
RUN npm ci --no-audit --no-fund

COPY . .
# Empty on purpose: the prebuild step writes runtime-config.js with "", so the app calls ${location.origin}/api
# and nginx forwards it to the API.
ENV ZH_API_BASE_URL=""
RUN npm run build

FROM nginxinc/nginx-unprivileged:1.28-alpine AS runtime

# Defaults for local runs; Railway sets PORT, and the web service sets API_INTERNAL_URL (scheme, host and port,
# no path and no trailing slash). DNS_RESOLVER is Railway's internal DNS.
ENV PORT=8080 \
    API_INTERNAL_URL=http://api.railway.internal:8080 \
    DNS_RESOLVER="[fd12::10]" \
    NGINX_ENVSUBST_FILTER="^(PORT|API_INTERNAL_URL|DNS_RESOLVER)$"

# Replaces the image's default.conf when the template is rendered at start.
COPY deploy/nginx/default.conf.template /etc/nginx/templates/default.conf.template
COPY --from=build /src/dist/angular-org-template/browser/ /usr/share/nginx/html/

EXPOSE 8080
