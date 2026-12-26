# GitHub Actions workflow

`<Codigoactivo/>` ships through a single gated flow that ends in the two container images production runs:

```text
push to master
  -> Release build, tests, >= 95% back-end and front-end coverage, linters and formatting
  -> Conventional Commits version resolution
  -> back-end and front-end images with build provenance and SBOM
  -> GitHub Container Registry, tag and GitHub Release
```

The entry point is [`ci.yml`](ci.yml). It is the only workflow that publishes and calls
[`docker-publish.yml`](docker-publish.yml) as a reusable workflow, which does not run independently or on a
schedule, so a release cannot run when validation fails. Only pushes to `master` start it, merged pull requests
included; open pull requests and pushes to `develop` run none of it. Runs are serialized without canceling an
active release; GitHub may replace a pending run with a newer push, whose commit range still includes
unreleased changes. [`codeql.yml`](codeql.yml) runs on its own and does not gate publishing.

## Quality gate

Two jobs must pass before publishing:

- `backend` builds the solution in the Release configuration and runs its architecture, unit and integration
  tests. The coverage of the unit and integration tests together must reach 95% of lines, branches and methods.
- `frontend` audits the npm dependencies, checks that the generated API client matches the contract, builds the
  SPA, runs its tests with the 95% coverage thresholds, and runs the linters and the formatting check.

The end-to-end and performance suites run only locally; see
[CONTRIBUTING.md](../../CONTRIBUTING.md#tests).

## CodeQL

Pushes to `develop` or `master` that change `backend/`, `frontend/`, `tests/` or the workflow itself start
CodeQL, which is independent of CI and does not gate publishing. A newer push to the same branch cancels the
scan in progress. Findings never fail the run; review them in the repository's code scanning alerts or in the
`codeql-sarif-<language>` workflow artifacts, retained for 7 days. Only a broken build, analysis or upload fails
it.

C# analysis uses a full .NET 11 build under CodeQL tracing, including source generators and test projects;
results located in `obj/` or `bin/` (generated code) are dropped before upload. JavaScript/TypeScript uses the
build-free analysis mode.

## Versioning

API and UI share one version and one GitHub release, tagged `vX.Y.Z`.
[`release-version.mjs`](../scripts/release-version.mjs) finds the highest stable `vX.Y.Z` tag and inspects every
commit after it; with no matching tag, the baseline is `0.0.0` and the full commit history is considered. The
highest applicable Conventional Commit change wins:

| Commit           | Version change |
| ---------------- | -------------- |
| `type!:`         | major          |
| `feat:`          | minor          |
| any other commit | patch          |

Any other commit includes `fix`, `perf`, `refactor`, `docs`, `chore`, Dependabot's `bump`, merge commits and
non-conventional subjects, so every merge or commit that reaches `master` publishes a release. Scopes are
optional; for squash merges use a conventional pull request title. Normal merges also inspect branch commits.
Only when there is no commit since the latest tag, as in a rerun of the released commit, is publishing skipped
for both containers. Rerunning a commit older than the latest release is rejected.

## Container publication

For a new version, [`docker-publish.yml`](docker-publish.yml) builds and pushes both images with the same
`X.Y.Z`, even when only one component changed:

| Component | Image                                            |
| --------- | ------------------------------------------------ |
| API       | `ghcr.io/hidden-space-xyz/codigoactivo-backend`  |
| UI        | `ghcr.io/hidden-space-xyz/codigoactivo-frontend` |

Only after both pushes succeed does the final job re-run version resolution, update the `latest` tags and
create one GitHub release with generated notes and pull commands for both images at the checked commit. GitHub
Actions needs permission to write repository contents, packages and security events.

## Dependency updates

Dependabot ([`dependabot.yml`](../dependabot.yml)) checks NuGet and npm packages, container images and GitHub
Actions and opens one grouped pull request against `develop` every Saturday at 00:00 (Europe/Madrid). Its
commits use the `bump` prefix, which publishes a patch release once it reaches `master`.

## Cutting a release

1. Merge normal work into `develop` using Conventional Commits.
2. Merge `develop` into `master`.
3. The workflow validates the exact `master` commit and publishes a new version for every merge or
   commit that reaches `master`.

Versions are not stored in project files, so there is no version file to raise.
[DEPLOYMENT.md](../../DEPLOYMENT.md#upgrading) explains how to move a running installation to the new version.
