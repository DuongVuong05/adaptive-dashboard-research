# Multi-stage Dockerfile for React TypeScript SPA + Nginx Alpine

# Stage 1: Build static assets
FROM node:20-alpine AS build
WORKDIR /app

# Copy dependency definitions and install cleanly
COPY package.json package-lock.json ./
RUN npm ci

# Copy source code and configurations
COPY . .

# Embed build-time environment variables for Vite
ARG VITE_API_BASE_URL=/api
ARG VITE_USE_MOCK_API=false
ENV VITE_API_BASE_URL=$VITE_API_BASE_URL
ENV VITE_USE_MOCK_API=$VITE_USE_MOCK_API

# Compile production bundle
RUN npm run build

# Stage 2: Serve static files with Nginx
FROM nginx:alpine AS final

# Remove default Nginx config and copy tailored SPA + proxy config
COPY nginx.conf /etc/nginx/conf.d/default.conf

# Copy compiled static files
COPY --from=build /app/dist /usr/share/nginx/html

EXPOSE 3000

CMD ["nginx", "-g", "daemon off;"]
