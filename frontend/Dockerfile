FROM node:22-alpine AS build
WORKDIR /app

COPY package.json package-lock.json ./
RUN npm ci

COPY . .

# Vite embeds these public values into the browser bundle at build time.
# An explicit API URL is required because Nginx does not proxy API requests.
ARG VITE_API_BASE_URL
ARG VITE_GOOGLE_CLIENT_ID=""
RUN test -n "$VITE_API_BASE_URL" \
    && npm run build

FROM nginx:stable-alpine AS runtime
COPY nginx.conf /etc/nginx/nginx.conf
COPY --from=build /app/dist/ /usr/share/nginx/html/

USER nginx
EXPOSE 8080
ENTRYPOINT ["nginx"]
CMD ["-g", "daemon off;"]
