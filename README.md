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

**Programming for everyone, free of charge and made in León.**

Visit it at **[codigoactivo.es](https://codigoactivo.es)**.

`<Codigoactivo/>` is a nonprofit association that has brought programming and computational thinking to children
and young people since 2016, through free, practical activities. This is its official website and the platform
behind it: families find events and sign up the whole household, and the team runs everything in one place,
from the first announcement to the certificate.

## What you can do

| You are…           | On the platform you can                                                                                                         |
| ------------------ | ------------------------------------------------------------------------------------------------------------------------------- |
| Just visiting      | Discover upcoming events and activities, read the news and browse the learning resources                                        |
| A family           | Sign up everyone from one account, accept and sign the terms on screen, rate events and download certificates as PNG or PDF     |
| An activity leader | See who is confirmed for the activities you lead                                                                                |
| Part of the team   | Publish content, manage events, signups and people, email participants, keep the inventory and follow the association's metrics |

The interface is in Spanish, with light and dark themes.

## Your data, protected

- **Two-step login for everyone** — A code by email or an authenticator app, on every account
- **Strong cryptography** — Argon2id protects the passwords; XChaCha20-Poly1305 encrypts authenticator secrets, queued emails and the history of personal data
- **No tracking** — No analytics, nothing loaded from third parties and only the cookies the site needs, so there is no cookie banner to dismiss
- **Your data is yours** — Download a copy of your household's data, withdraw your consents or delete your account yourself
- **Minors in safe hands** — Only adults register, and only a parent or legal guardian adds a minor

[SECURITY.md](SECURITY.md) explains every measure in detail.

## Technology

| Area         | Built with                                                                                                                    |
| ------------ | ----------------------------------------------------------------------------------------------------------------------------- |
| Website      | Vue 3, TypeScript, Vite, Element Plus, TanStack Query, Tiptap, Chart.js                                                       |
| API          | ASP.NET Core on .NET 10, EF Core, OpenAPI                                                                                     |
| Database     | PostgreSQL 19                                                                                                                 |
| Cryptography | Argon2id, XChaCha20-Poly1305 and HKDF-SHA256 from libsodium, TOTP with Otp.NET                                                |
| Design       | Clean Architecture, DDD and CQRS in the API; Feature-Sliced Design in the website                                             |
| Quality      | At least 95% test coverage in both, end-to-end tests with Playwright, load tests with k6, CodeQL and SonarQube Cloud analysis |
| Runtime      | Hardened Docker containers behind an unprivileged nginx                                                                       |

## Get involved

- **Run it** — Every release publishes ready-to-run images; [DEPLOYMENT.md](DEPLOYMENT.md) explains how to put them in production
- **Improve it** — [CONTRIBUTING.md](CONTRIBUTING.md) has all you need to work on the code
- **Keep it safe** — Report vulnerabilities privately, as [SECURITY.md](SECURITY.md#reporting-a-vulnerability) describes

## License

Free software, released under the [GNU General Public License v3.0](LICENSE).

<p>
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="https://raw.githubusercontent.com/hidden-space-xyz/hidden-space-xyz/main/assets/dark/tide-codigoactivo.svg" />
    <img src="https://raw.githubusercontent.com/hidden-space-xyz/hidden-space-xyz/main/assets/light/tide-codigoactivo.svg" width="100%" alt="" />
  </picture>
</p>
