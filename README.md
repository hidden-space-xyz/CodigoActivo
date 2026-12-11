<p>
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="https://raw.githubusercontent.com/hidden-space-xyz/hidden-space-xyz/main/assets/dark/hero-codigoactivo.svg" />
    <img src="https://raw.githubusercontent.com/hidden-space-xyz/hidden-space-xyz/main/assets/light/hero-codigoactivo.svg" width="100%" alt="Código Activo. Website and platform of a coding nonprofit in León." />
  </picture>
</p>

<p align="center">
  <img alt=".NET" src="https://img.shields.io/badge/.NET_10-512BD4?style=for-the-badge&logo=dotnet&logoColor=white" />
  <img alt="Vue" src="https://img.shields.io/badge/Vue_3-4FC08D?style=for-the-badge&logo=vuedotjs&logoColor=white" />
  <img alt="TypeScript" src="https://img.shields.io/badge/TypeScript-3178C6?style=for-the-badge&logo=typescript&logoColor=white" />
  <img alt="PostgreSQL" src="https://img.shields.io/badge/PostgreSQL_19-4169E1?style=for-the-badge&logo=postgresql&logoColor=white" />
  <img alt="Docker" src="https://img.shields.io/badge/Docker-2496ED?style=for-the-badge&logo=docker&logoColor=white" />
  <img alt="License" src="https://img.shields.io/badge/GPL--3.0-red?style=for-the-badge&logo=gnu&logoColor=white" />
</p>

<p align="center">
  <img alt="Release" src="https://img.shields.io/github/v/release/hidden-space-xyz/CodigoActivo?style=for-the-badge&label=Release&color=2EA44F&logo=github&logoColor=white" />
  <img alt="CI" src="https://img.shields.io/github/actions/workflow/status/hidden-space-xyz/CodigoActivo/ci.yml?style=for-the-badge&label=CI&logo=githubactions&logoColor=white" />
  <a href="https://github.com/hidden-space-xyz/CodigoActivo/actions/workflows/codeql.yml">
    <img alt="CodeQL" src="https://img.shields.io/github/actions/workflow/status/hidden-space-xyz/CodigoActivo/codeql.yml?branch=develop&style=for-the-badge&label=CodeQL&logo=github&logoColor=white" />
  </a>
</p>

<p align="center">
  <a href="https://sonarcloud.io/summary/overall?id=hidden-space-xyz_CodigoActivo">
    <img alt="Security" src="https://img.shields.io/badge/dynamic/xml?url=https%3A%2F%2Fsonarcloud.io%2Fapi%2Fproject_badges%2Fmeasure%3Fproject%3Dhidden-space-xyz_CodigoActivo%26metric%3Dsecurity_rating&query=%2F%2F%2A%5Blocal-name%28%29%3D%27text%27%5D%5Blast%28%29%5D&label=Security&style=for-the-badge&logo=sonarqubecloud&logoColor=white&color=126ED3" />
  </a>
  <a href="https://sonarcloud.io/summary/overall?id=hidden-space-xyz_CodigoActivo">
    <img alt="Reliability" src="https://img.shields.io/badge/dynamic/xml?url=https%3A%2F%2Fsonarcloud.io%2Fapi%2Fproject_badges%2Fmeasure%3Fproject%3Dhidden-space-xyz_CodigoActivo%26metric%3Dreliability_rating&query=%2F%2F%2A%5Blocal-name%28%29%3D%27text%27%5D%5Blast%28%29%5D&label=Reliability&style=for-the-badge&logo=sonarqubecloud&logoColor=white&color=126ED3" />
  </a>
  <a href="https://sonarcloud.io/summary/overall?id=hidden-space-xyz_CodigoActivo">
    <img alt="Maintainability" src="https://img.shields.io/badge/dynamic/xml?url=https%3A%2F%2Fsonarcloud.io%2Fapi%2Fproject_badges%2Fmeasure%3Fproject%3Dhidden-space-xyz_CodigoActivo%26metric%3Dsqale_rating&query=%2F%2F%2A%5Blocal-name%28%29%3D%27text%27%5D%5Blast%28%29%5D&label=Maintainability&style=for-the-badge&logo=sonarqubecloud&logoColor=white&color=126ED3" />
  </a>
</p>

# 🌐 &lt;Codigoactivo/&gt;

Official website and management platform for `<Codigoactivo/>`, a nonprofit association in León that
introduces young people to programming and computational thinking through free, practical activities. It
provides a public site for events and resources, self-service registration with mandatory two-factor login
(emailed code or authenticator app), activity signup and participation history, event ratings and
certificates, and an administration area for content, events, users, email, legal policies, the inventory,
metrics and the audit and diagnostic logs. Editors publish content; administrators also manage people. The
interface is Spanish, managed through Vue I18n.

## Technology

| Area     | Main technologies                                                                                     |
| -------- | ----------------------------------------------------------------------------------------------------- |
| Backend  | ASP.NET Core on .NET 10, EF Core, PostgreSQL 19, Argon2id, Otp.NET, MailKit, OpenAPI                  |
| Frontend | Vue 3, Vite, TypeScript, Element Plus, TanStack Query, Vue I18n, Tiptap, Chart.js, Orval              |
| Quality  | .NET analyzers, CSharpier, ESLint, Stylelint, Steiger, Knip, Prettier, `vue-tsc`                      |
| Tests    | xUnit v3, AwesomeAssertions, NSubstitute, Testcontainers, Vitest, Vue Test Utils, MSW, Playwright, k6 |
| Runtime  | Docker Compose and unprivileged nginx                                                                 |

## Repository

```text
CodigoActivo/
├── backend/    ASP.NET Core API organized in five projects
├── frontend/   Vue single-page application organized with Feature-Sliced Design
└── tests/      Tests of the whole running stack: the Playwright end-to-end and k6 performance suites
```

The browser always uses one origin. In development Vite proxies `/api`; in the container stack nginx serves
the SPA and proxies API traffic. See [ARCHITECTURE.md](ARCHITECTURE.md) for the design and boundaries.

## Quick start with Docker

### Local development stack

From a clone, Compose automatically merges `docker-compose.override.yml`, the
[development overlay](DEPLOYMENT.md#development-overlay), which delivers every email (including login codes)
to a bundled Mailpit catcher, so no SMTP server is needed locally.

```bash
cp .env.example .env
# Set BOOTSTRAP_ADMIN_EMAIL in .env.
mkdir -m 700 secrets
openssl rand -base64 32 | tr -d '\r\n' > secrets/postgres_password
openssl rand -base64 32 | tr -d '\r\n' > secrets/data_protection_key
touch secrets/smtp_password
docker compose up --build
```

The SPA is at <http://localhost:8080>, the API at <http://localhost:5150>, Swagger at
<http://localhost:5150/swagger> and the caught mail at <http://localhost:8025>. The overlay also publishes
PostgreSQL on port `5432`. Set the password of `BOOTSTRAP_ADMIN_EMAIL` through the password reset of the login
page; Mailpit catches its email.

> [!WARNING]
> The development overlay builds local code, relaxes API container hardening and publishes the database and
> the Mailpit inbox. Do not use it for production.

To run the applications directly with hot reload instead of full containers, see
[CONTRIBUTING.md](CONTRIBUTING.md#local-setup).

### Production stack

The base Compose file pulls released images from GitHub Container Registry (GHCR) and does not depend on a
repository clone. Follow [DEPLOYMENT.md](DEPLOYMENT.md#first-production-start) to start it.

## Documentation

| Document                                                   | Purpose                                                                        |
| ---------------------------------------------------------- | ------------------------------------------------------------------------------ |
| [ARCHITECTURE.md](ARCHITECTURE.md)                         | Domain language, boundaries, data flow and API contract                        |
| [CONTRIBUTING.md](CONTRIBUTING.md)                         | Local setup, commands, migrations, test suites and pull requests               |
| [DEPLOYMENT.md](DEPLOYMENT.md)                             | Compose, environment variables, email delivery and releases                    |
| [SECURITY.md](SECURITY.md)                                 | Vulnerability reporting, authentication, abuse controls, privacy and retention |
| [AGENTS.md](AGENTS.md)                                     | Repository guidance for coding agents                                          |
| [backend/AGENTS.md](backend/AGENTS.md)                     | Backend coding conventions and tests                                           |
| [frontend/AGENTS.md](frontend/AGENTS.md)                   | Frontend coding conventions and tests                                          |
| [tests/e2e/AGENTS.md](tests/e2e/AGENTS.md)                 | End-to-end suite conventions                                                   |
| [tests/performance/AGENTS.md](tests/performance/AGENTS.md) | Performance suite conventions                                                  |

## License

Released under the [GNU General Public License v3.0](LICENSE).

<p>
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="https://raw.githubusercontent.com/hidden-space-xyz/hidden-space-xyz/main/assets/dark/tide-codigoactivo.svg" />
    <img src="https://raw.githubusercontent.com/hidden-space-xyz/hidden-space-xyz/main/assets/light/tide-codigoactivo.svg" width="100%" alt="" />
  </picture>
</p>
