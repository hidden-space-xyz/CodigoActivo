# syntax=docker/dockerfile:1

FROM mcr.microsoft.com/playwright:v1.65.2-noble
WORKDIR /repo/tests/e2e
COPY package.json package-lock.json ./
RUN npm ci --no-audit --no-fund --ignore-scripts
COPY --from=contract models /repo/frontend/src/shared/api/generated/models
COPY --from=locales locales /repo/frontend/src/shared/i18n/locales
COPY playwright.config.ts tsconfig.json ./
COPY specs specs
COPY support support
CMD ["npx", "playwright", "test"]
