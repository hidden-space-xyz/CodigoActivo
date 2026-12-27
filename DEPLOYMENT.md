# Deployment

The production distribution is the root `docker-compose.yml`. It pulls released images from GitHub Container
Registry (GHCR) and reads configuration from a sibling `.env` file and secrets from a sibling `secrets/`
directory; it does not require a repository clone.

> [!WARNING]
> Running Compose inside a clone without `-f` also loads `docker-compose.override.yml`, a development overlay
> that builds local code, publishes the database and weakens container isolation. Use
> `docker compose -f docker-compose.yml ...` for production from a clone.

## Production topology

| Service | Image                                                   | Exposure and role                                                                |
| ------- | ------------------------------------------------------- | -------------------------------------------------------------------------------- |
| `db`    | `postgres:19-alpine`                                    | PostgreSQL on the internal `backend` network; no production host port            |
| `api`   | `ghcr.io/hidden-space-xyz/codigoactivo-backend:latest`  | ASP.NET Core on `api:8080`; reachable only by the Compose networks               |
| `web`   | `ghcr.io/hidden-space-xyz/codigoactivo-frontend:latest` | Unprivileged nginx serving the SPA and proxying API/SEO routes; host port `8080` |

The shipped mapping is `0.0.0.0:8080:8080`, so `web` listens on all host IPv4 interfaces over plain HTTP and
expects the [external proxy](#tls-and-proxy-boundary) that terminates TLS in front. Networks: `frontend`
(shared by `web` and `api`) and internal-only `backend` (shared by `api` and `db`), both with IPv6 disabled.
The application accepts IPv4 clients only.

| Volume      | Contents                                                                        |
| ----------- | ------------------------------------------------------------------------------- |
| `db-data`   | PostgreSQL data, including the API's diagnostic and audit logs and queued email |
| `api-files` | Uploaded images, re-encoded as two WebP variants each                           |
| `api-state` | The immutable demo/normal deployment-mode choice                                |
| `logs-db`   | PostgreSQL log files, one per weekday                                           |

Neither `.env.example` nor Compose defines `PGDATA`; PostgreSQL uses the default data directory inside the
volume mounted at `/var/lib/postgresql`.

The container clock runs in UTC, as do the PostgreSQL log files and the daily partitions of the API's log
tables; only the application clock follows `APP_TIMEZONE`, which the log pages also use for their day filters.

The API stores its logs in two PostgreSQL tables, which administrators read on the «Diagnóstico» and
«Auditoría» pages, and PostgreSQL writes its own log files into `logs-db`; container logging keeps only what
cannot reach the database. [SECURITY.md](SECURITY.md#logging) describes what each log holds and every
retention.

The `api` image is chiseled Ubuntu 26.04, with no shell or package manager, so `docker compose exec` cannot
open a shell in it; `web` is built on the official nginx `stable-alpine-slim` image, with its Alpine packages
upgraded, and runs as the unprivileged `nginx` user. The .NET 11 runtime of `api` does not start on an x64 CPU
below x86-64-v2 (SSE4.2 and POPCNT); a virtual server with a generic CPU model may hide those instructions.

Both application containers run as non-root, drop Linux capabilities, use `no-new-privileges` and have
read-only root filesystems with explicit writable mounts. `db` also uses `no-new-privileges` and keeps only the
capabilities its entrypoint needs to fix the volume ownership and switch to the `postgres` user (`CHOWN`,
`DAC_OVERRIDE`, `FOWNER`, `SETGID`, `SETUID`); its entrypoint also hands `logs-db` to that user.

Health checks target `pg_isready` (`db`, which `api` waits for), `/api/auth/csrf` (API, which `web` waits for,
through a probe bundled in its image) and `/healthz` (nginx).

nginx gzips text responses of 1 KiB or more on the fly, both static files and proxied API responses; the API
itself does not compress. The `web` image build also stores a `.gz` sibling of each text asset, which nginx
serves directly (`gzip_static`).

### Encryption at rest

The volumes hold most personal data in clear ([SECURITY.md](SECURITY.md#data-protection) lists what the API
encrypts), so keep Docker's data directory, `secrets/` and swap on an encrypted disk; LUKS2 with its defaults
(AES-256) is enough. That protects a stolen, discarded or cloned disk, not a running server or the
[backups](#backups) taken from it.

### Capacity and rate limits

nginx allows 24,576 connections per worker and 20,000 requests at once in the whole server (`web`'s open-file
limit is raised to 65,536). It buffers each request body in memory or in `web`'s `/tmp/client_temp`, a 512 MB
tmpfs of its own, before passing it to the API, spools large responses to `/tmp`, a 256 MB tmpfs, and reuses up
to 256 idle connections to the API per worker, since opening one per request would run out of local ports at a
few hundred requests per second. The API opens at most 90 PostgreSQL connections, plus the three of its log
pool, under PostgreSQL's default of 100, leaving a few for administration. The request, connection and
credential limits of nginx and the API are in [SECURITY.md](SECURITY.md#rate-and-concurrency-limits).

## First production start

```bash
curl -LO https://raw.githubusercontent.com/hidden-space-xyz/CodigoActivo/master/docker-compose.yml
curl -Lo .env https://raw.githubusercontent.com/hidden-space-xyz/CodigoActivo/master/.env.example
# Edit .env and set the values described below.
mkdir -m 700 secrets
openssl rand -base64 32 | tr -d '\r\n' > secrets/postgres_password
openssl rand -base64 32 | tr -d '\r\n' > secrets/data_protection_key
touch secrets/smtp_password secrets/data_protection_key_previous
docker compose up -d
docker compose ps
docker compose logs api
docker compose exec db sh -c 'tail -n 100 /var/log/postgresql/postgresql-*.log'
```

In `.env`, set every variable that [Environment variables](#environment-variables) marks as required:
`APP_BASE_URL` is the final public HTTPS origin, without path, query or fragment; `DEMO_MODE` is permanent for
these volumes; `BOOTSTRAP_ADMIN_EMAIL` is used only while the user table is empty. Add `SMTP_USERNAME`, and its
password in `secrets/smtp_password`, when the server needs a login; [Secrets](#secrets) has the file rules.
Once the stack runs, put the [external proxy](#tls-and-proxy-boundary) in front of port `8080`, then set the
initial administrator's first password through the login page's password reset
(see [Initial administrator](#initial-administrator)).

`docker compose logs api` shows only a failed start (its fatal event) and failures of the logging pipeline;
everything else the API logs is on the «Diagnóstico» page. The last command shows the PostgreSQL log files.

Every login is completed with a one-time code, emailed unless the user enrolled an authenticator app, so
startup fails in every environment when `SMTP_HOST` or `SMTP_FROM_ADDRESS` is missing or `SMTP_PORT` is outside
1–65535. It also fails in every environment when `DATA_PROTECTION_KEY` is not 32 random bytes in Base64 (it is
refused when every byte is printable, as in an encoded password, or when all bytes are equal), when
`DATA_PROTECTION_KEY_PREVIOUS` is neither empty nor such a key, or when the database is encrypted under a key
that is neither of the two. Production startup (`ProductionConfiguration`) also fails when:

- `POSTGRES_PASSWORD` has fewer than 16 characters;
- `APP_BASE_URL` is not a clean HTTPS origin on a public DNS name (IP addresses, localhost and reserved
  example/test domains are rejected);
- the SMTP host or sender is invalid, `SMTP_SECURITY` is `None` or `Auto`, or only one of `SMTP_USERNAME` and
  `secrets/smtp_password` is set;
- any of `LEGAL_NAME`, `LEGAL_TAX_ID`, `LEGAL_ADDRESS`, `LEGAL_REGISTRY` or `LEGAL_EMAIL` is blank.

Every setting, `DEMO_MODE` included, is checked before anything is written to `api-state` or the database, and
a `DEMO_MODE` that differs from the [locked one](#demo-mode) is refused then too. The key the database is
encrypted under is checked right after the migrations. `BOOTSTRAP_ADMIN_EMAIL` is
checked after the database is migrated and its catalogs are seeded, and the mode is locked only after that
check, so a start that fails there has migrated the database but written no mode lock. Demo seeding runs after
the lock: a start that fails in it keeps the lock and seeds again on the next start.

The privacy and cookie policies are not in the repository: administrators write and publish them in
«Políticas» of the administration panel, and the database keeps every version. A new installation without demo
data starts without them, and `/privacy` and `/cookies` say they are not published yet, so publish both before
opening the site. They state the log retentions, the cookies and the hosting, email and file storage
providers; when any of these changes, publish new versions in the same release.

## TLS and proxy boundary

The external proxy must:

- terminate HTTPS and redirect or refuse plain HTTP itself: neither nginx nor the API redirects (the container
  has no HTTPS port);
- overwrite client-supplied forwarding headers and send the effective scheme as `X-Forwarded-Proto`, replacing
  any value rather than appending to it: nginx counts only `https` as HTTPS, so an appended list such as
  `https, http` or a missing header reads as `http`, and nginx then skips HSTS and forwards `http` to the API;
- negotiate TLS 1.3 with the hybrid post-quantum key exchange `X25519MLKEM768` (RFC 10024) with every browser
  that offers it ([why](SECURITY.md#post-quantum-cryptography)) and keep a classical one for the rest. Proxies
  built with OpenSSL 3.5 or Go 1.24, or later, do it by default unless their configuration, or the system crypto
  policy as in RHEL 9 and its derivatives, lists other curves; a list must start with the hybrid, followed by
  `secp384r1`;
- present an ECDSA P-384 certificate from a CA that also signs with P-384, such as Let's Encrypt (`EC384`,
  `p384` or `secp384r1` in the ACME client). Avoid P-256: Chrome stops trusting CA keys of that size on
  15 March 2027 and discourages it for the server's own;
- run on the same host as `web` or reach port `8080` through an encrypted tunnel (WireGuard needs a
  `PresharedKey` to resist quantum computers), since that hop carries passwords, cookies and personal data in
  clear, and be the only one that reaches the port. Docker publishes ports past host firewalls such as `ufw`:
  filter it in the `DOCKER-USER` chain or in the provider's firewall;
- use IPv4 loopback or private addresses (`127.0.0.0/8` and RFC 1918), as the Compose networks must: the
  forwarded client address is trusted only from those, so a proxy on any other address puts every client in a
  single shared rate-limit partition, and IPv6 clients get 403;
- pass the public host name in `Host`: in Production the API only accepts the host of `APP_BASE_URL` (plus
  `localhost`, `127.0.0.1` and `api`) and answers any other with 400;
- keep `Accept-Encoding`, which nginx needs to compress responses;
- pass the one-click unsubscribe `POST` of [news email](#email-delivery) through unchanged.

Check the key exchange with OpenSSL 3.5 or later, after every change of the proxy:

```bash
openssl s_client -connect <host>:443 </dev/null 2>&1 | grep -E 'Negotiated TLS1.3 group|Peer Temp Key'
```

It must print `Negotiated TLS1.3 group: X25519MLKEM768`; any other output, or none, means that the exchange was
classical or that the connection failed. Behind a CDN this only checks its edge, so check the origin too.

[SECURITY.md](SECURITY.md#transport-and-proxy-trust) explains which header each hop trusts and why.
`APP_BASE_URL` controls links in email and the URLs generated in `/sitemap.xml` and `/robots.txt`; it must
match the public origin.

## Environment variables

These variables are the whole deployment configuration: the base Compose file forwards exactly this list to
the API, and every other value is fixed in code (see [Fixed settings](#fixed-settings)). Compose fixes the
database connection itself (host `db`, database and user `codigoactivo`, on the default port `5432`), and the
API reaches PostgreSQL only over the internal `backend` network. Optional variables take the listed default
when empty or missing. `.env.example` lists every variable with an empty value.

| Variable                | Meaning                                                                       | Default                                     |
| ----------------------- | ----------------------------------------------------------------------------- | ------------------------------------------- |
| `APP_BASE_URL`          | Public origin for links and SEO output                                        | Required in Production                      |
| `APP_TIMEZONE`          | IANA time-zone ID used by the application clock                               | `Europe/Madrid`                             |
| `DEMO_MODE`             | `true` or `false`; locked on first start                                      | Required                                    |
| `BOOTSTRAP_ADMIN_EMAIL` | Initial administrator email for an empty database                             | Required on an empty database               |
| `SMTP_HOST`             | SMTP host; always required because login codes are emailed                    | Required                                    |
| `SMTP_PORT`             | SMTP port                                                                     | `587`                                       |
| `SMTP_SECURITY`         | `StartTls`, `SslOnConnect`, `None` or `Auto`; Production rejects the last two | `SslOnConnect` on port 465, else `StartTls` |
| `SMTP_USERNAME`         | SMTP username; set exactly when `secrets/smtp_password` is not empty          | No login                                    |
| `SMTP_FROM_ADDRESS`     | Single sender address                                                         | Required                                    |
| `SMTP_FROM_NAME`        | Sender display name                                                           | `Código Activo`                             |
| `SMTP_MAX_PER_MINUTE`   | Messages the SMTP provider accepts per minute; delivery never goes faster     | `30`                                        |
| `SMTP_MAX_PER_DAY`      | Messages the SMTP provider accepts in a rolling 24 hours                      | `2000`                                      |
| `LEGAL_NAME`            | Registered name of the association, shown as data controller                  | Required in Production                      |
| `LEGAL_TAX_ID`          | Tax identification number (NIF) of the association                            | Required in Production                      |
| `LEGAL_ADDRESS`         | Registered postal address of the association                                  | Required in Production                      |
| `LEGAL_REGISTRY`        | Register of associations and entry number                                     | Required in Production                      |
| `LEGAL_EMAIL`           | Contact mailbox on the site and in the footer of news email                   | Required in Production                      |
| `LEGAL_PHONE`           | Contact phone published in the footer, the about page and the privacy policy  | Not published                               |

The site and news email read the association's legal identity and contact details from the `LEGAL_*`
variables (the site through `GET /api/legal-entity`). The start fails when `LEGAL_EMAIL` is not a single
address, `LEGAL_PHONE` is not a phone number of 7 to 15 digits or any other `LEGAL_*` value is over 300
characters. These are deployment settings rather than code so that personal details, such as a home address or
a private phone, never reach the public repository; the association's public identity (name, domain, social
profiles) is in code.

### Secrets

Secrets are Compose file secrets, not environment variables, so they stay out of `docker inspect`,
`docker compose config` and the process environment. Each file in the git-ignored `secrets/` directory is
mounted at `/run/secrets/<name>`, and the API reads it as the configuration key named after the file
(`postgres_password` is `POSTGRES_PASSWORD`); a secret file wins over an environment variable with the same
name.

| File                                   | Meaning                                                                                                                                                     |
| -------------------------------------- | ----------------------------------------------------------------------------------------------------------------------------------------------------------- |
| `secrets/postgres_password`            | Database password, read by PostgreSQL on its first initialization and by the API; 16+ characters in Production                                              |
| `secrets/data_protection_key`          | 32 random bytes in Base64; every encryption key and the one-time code key derive from it; replaced only by [rotating it](#rotating-the-data-protection-key) |
| `secrets/data_protection_key_previous` | The key being replaced, only during a [rotation](#rotating-the-data-protection-key); empty otherwise                                                        |
| `secrets/smtp_password`                | SMTP password; empty when the server needs no login                                                                                                         |

All four files must exist. A single trailing newline is ignored, but a carriage return is not: PostgreSQL
strips it from its password and the API keeps it, so a CRLF file (as Windows tools write) fails the database
login. Keep the directory private to the deployment account (`0700`) and the files readable (`0644`): Compose
without Swarm bind-mounts them unchanged, and the containers read them as unprivileged users. PostgreSQL reads
its password only when it initializes an empty volume, so rotating it means changing both the `codigoactivo`
role and `secrets/postgres_password`.

For a direct `dotnet run`, secrets are plain environment variables with those uppercase names. Missing
`POSTGRES_HOST`, `POSTGRES_PORT`, `POSTGRES_DB` and `POSTGRES_USER` fall back to `localhost:5432` and database
and user `codigoactivo`, and a missing `POSTGRES_PASSWORD` to an empty one; missing `APP_BASE_URL` falls back
to `http://localhost:5173` and missing `APP_TIMEZONE` to the machine's time zone. SMTP has no fallback: point
`SMTP_HOST` at a mail catcher such as the development overlay's Mailpit (`localhost:1025`, security `None`),
where login codes can also be read.

#### Rotating the data protection key

Rotate `DATA_PROTECTION_KEY` once a year and whenever it may have [leaked](SECURITY.md#data-protection). Make a
[backup](#backups) and check that the current key is in its two safe places. Then run this, which writes the
files in place, so the container can still read them, and does nothing while a previous key is set:

```bash
[ ! -s secrets/data_protection_key_previous ] &&
  cat secrets/data_protection_key > secrets/data_protection_key_previous &&
  openssl rand -base64 32 | tr -d '\r\n' > secrets/data_protection_key &&
  docker compose restart api
```

Before it accepts requests, that start encrypts again under the new key the authenticator secrets, the data
history and the queued email, in one transaction. It also closes every session, and pending codes and links and
the unsubscribe links already sent or queued stop working. If the start fails, fix the cause and only restart
`api`: the data stays under the previous key until a start completes the rotation.

Once `docker compose ps` shows `api` healthy, save the new key in the two safe places and empty the previous
one; every start warns on the «Diagnóstico» page while it is still set:

```bash
: > secrets/data_protection_key_previous
```

Keep the old key, away from the backups made under it, until they are deleted. To restore one of them, leave the
current key in place and write the old one to `secrets/data_protection_key_previous`, so the start rotates what it
restored; a replaced key never goes back to `secrets/data_protection_key`.

When the key of a database is lost for good, nothing recovers what was encrypted under it. To start with a new
one, delete the key check and return everyone to emailed codes, since no authenticator works any more; the start
then drops the queued mail, and the earlier data history stays unreadable:

```bash
docker compose exec db psql -U codigoactivo -d codigoactivo -c "
  DELETE FROM data_protection_key_check;
  UPDATE users SET two_factor_method = 'Email', authenticator_key = NULL, authenticator_last_used_step = NULL,
    pending_authenticator_key = NULL, pending_authenticator_expires_at = NULL;"
```

### Fixed settings

Security, abuse and retention values are fixed in code, so no deployment can weaken them through
configuration:

- lifetimes, lockouts and resend waits of passwords, sessions and one-time codes;
- rate and concurrency limits;
- request, upload and email limits, the email guard and the email queue;
- the retention of logs, accounts and the data history.

Their values are documented with the control they belong to, in [SECURITY.md](SECURITY.md) and, for the email
queue, in [Email delivery](#email-delivery). `appsettings.json` holds only the framework's log levels and host
filter. Changing a fixed value is a code change, released like any other.

The login checkbox (`pages.login.keepSignedIn` in `frontend/src/shared/i18n/locales/es.json`) and the
published privacy and cookie policies state the session and challenge lifetimes and the retentions; changing
any of them requires updating the checkbox and publishing new versions of the policies.

## Initial administrator

When the user table is empty, startup requires a valid `BOOTSTRAP_ADMIN_EMAIL` and creates the initial
administrator before accepting requests, with a random password that is discarded: set the first password
through the login page's password reset for that email, which also proves the mailbox and SMTP work. The
account is seeded with the fixed DNI/NIE `00000000T`; change it from the administrator's profile after the
first login, since no other account can register with that value while it is in use. Once any user exists,
`BOOTSTRAP_ADMIN_EMAIL` is ignored. The initial administrator has a fixed id, can be neither deleted nor
demoted, and receives the content of deleted accounts; startup refuses a database that has users but not that
account.

The initial administrator also holds the designation for data protection, which lets one account consult the
blocked data (see [SECURITY.md](SECURITY.md#blocked-data-consultations)), until it designates another account
in the application. Designate the account of the person the board named in writing. Its email must be a
personal mailbox, never a shared one such as `LEGAL_EMAIL`: whoever reads the mailbox can reset the password
and, while the account uses emailed codes, also receives its second factor.

## Demo mode

On first start the API writes the selected `DEMO_MODE` value to `/app/state/deployment-mode` in `api-state`;
later starts must use the same value. The file is written in every case except Development outside a
container (the API image declares `DOTNET_RUNNING_IN_CONTAINER=true`, and `1` is accepted too), so a local
`dotnet run` still validates `DEMO_MODE` but writes nothing to the developer's filesystem, while the
development overlay does lock the mode.

Demo mode seeds realistic content and invented accounts of every type and staff role, which
[cannot sign in](SECURITY.md#demo-mode), under `demo.codigoactivo.es`, so every page has something to show:
events in every stage with signups, terms decisions and ratings, an inventory that uses every column type, and
earlier versions of the conditions and the legal policies. The initial administrator gets signups of their own
and invented dependents. One registration waits for its verification: the purge erases it after a day and each
start brings it back. Whoever demonstrates the site signs in as the initial administrator, the only account
that can; its password reset and login codes arrive at `BOOTSTRAP_ADMIN_EMAIL` through the configured SMTP
server. Seeding generates its sample images locally, so it needs no network: color gradients, and sponsor logos
that recolor the association's logo in one hue per sponsor. A start stops if demo seeding, logs and data
history included, has not finished within five minutes.

Demo mode also fills the diagnostic and audit logs with an invented three-week history that follows the demo
data: logins, signups, published content, inventory changes, a password attack, email outages and slow
requests. A later start writes a new one once the audit log holds no entry of a demo account younger than
the diagnostic retention; entries already past the retention of their log are left out. A failure to write it
is logged as a warning and does not stop the start.

Finally, demo mode replays a year of changes and erasures of personal data through the data history, so
«Archivo legal» has something to consult: demo accounts that replaced their email and phone, withdrew their
news consent, left an activity or deleted a rating, and three former accounts erased by their holder together
with a dependent, by the administrator and by the purge of unverified accounts. On top of that history it
records consultations of several requesters and the claims they hold, two open and one lifted. The replay
runs once, in one transaction, while the history holds nothing about those former accounts; a failure stops
that start.

Changing the mode requires destroying all named volumes, and with them all application data:

```bash
docker compose down -v
docker compose up -d
```

> [!CAUTION]
> `docker compose down -v` permanently deletes the database, uploads and mode lock. Use it only for a
> deliberately disposable environment.

## Email delivery

Every email, automatic or manual, is stored in a PostgreSQL outbox (`email_outbox_messages`,
`email_outbox_contents`, `email_outbox_content_parts`) and delivered in the background by the
`EmailOutboxDeliveryWorker` hosted service; a request that queues email returns once the row is committed, not
once SMTP accepts it. Only codes pass the email guard first (limits in
[SECURITY.md](SECURITY.md#email-abuse-controls)); every other message is always stored, and a new message on
the same topic to the same address (a new code, a new alert of one kind, a new decision on one signup)
replaces the one still waiting. A manual email to several recipients is refused with `EmailSendFailed` when it
would leave more than 2,000 such messages waiting, or with `EmailAttachmentsTooLarge` when it is larger than
the `SIZE` the SMTP server announced. The response to a send (`{ queued, skipped }`) reports what was accepted,
not what was delivered.

The API runs as one instance, whose worker delivers the outbox one run at a time. The worker polls every 5
seconds, is woken at once by enqueues, and claims up to 10 due messages in priority order: second-factor
codes, then the mail anyone can ask for (verification, email-in-use and password-reset messages), then the
other automatic messages, then manual email. A run sends them one after another over one SMTP connection, each
within 60 seconds, never faster than `SMTP_MAX_PER_MINUTE`. Over a rolling 24 hours, counted in
`email_delivery_hours` so restarts keep it, the other automatic messages and manual email stop at 80% of
`SMTP_MAX_PER_DAY`, the mail anyone can ask for at 90% and second-factor codes at 100%. The other automatic
messages and manual email are also paced per recipient with the per-address budgets of the
[email guard](SECURITY.md#email-abuse-controls): a message over its recipient's share waits, without spending
an attempt.

A recipient whose address cannot be used in a message or is refused for good (5xx with enhanced status 5.1 or
5.2), a message too large or content that `DATA_PROTECTION_KEY` cannot decrypt is removed and logged. A failure
that may pass is retried after 1, 5 and 30 minutes and then every hour: a recipient the server defers (4xx) or
refuses for another reason (a relay's policy or quota), or any other reply to the message. These never pause the
delivery, because whoever registers an account chooses its address and its name.

An unreachable server, a refused login or sender, a `421`, or three different messages in a row failing for an
unknown cause (copies of one mailing count once) pause the whole delivery for 1, 2, 5, 10 and then 30 minutes,
handing the claimed messages back untried.

Messages expire instead of running out of attempts: codes with their own lifetime, other mail after 3 days;
the coming-of-age notice and the notices to the legal contact never expire.

Delivery is at-least-once: a crash between a successful send and removing the row can resend it. Shutdown only
waits for the send in flight, up to 20 seconds, below the API service's 30-second `stop_grace_period`, and
hands the rest of the claimed messages back untried, due at once; a send still running after those 20 seconds
stays due and goes again after the restart. These values live in `EmailQueueOptions` and cannot be configured;
only the provider pace is.

The legal contact (`LEGAL_EMAIL`) is told about withdrawn consents and opened consultations of the blocked data
by `ScheduledJobsWorker`, 30 seconds after startup and then every minute: each kind goes in one email listing up
to 50 of them, and the next one waits until that email has left the outbox. What it tells stays marked in the
database until the email is queued, so nothing is lost to a failure or a restart.

A pause (`EmailDeliveryPaused`), expired messages (`EmailsExpired`), never-expiring notices waiting more than
24 hours (`EmailsOverdue`) and an exhausted anonymous budget (`GlobalEmailBudgetExhausted`) are logged as
`Error`; a refused message (`EmailRejected`), a nearly spent daily limit (`EmailDailyLimitReached`) and each
failed attempt (`EmailDeliveryAttemptFailed`) as `Warning`. Repeated pauses, attempt failures, daily-limit
alerts, failed runs and failed removals are logged at most once every 15 minutes. Recipient pacing and an
incomplete shutdown drain are not logged. See [SECURITY.md](SECURITY.md#logging) for where these events are
written.

News email carries the one-click unsubscribe of RFC 8058, a `POST` to
`APP_BASE_URL/api/emails/unsubscribe/one-click` that [SECURITY.md](SECURITY.md#email-abuse-controls)
describes. The API does not sign mail: mail clients only offer the button when the relay behind `SMTP_HOST`
signs it with DKIM for the domain of `SMTP_FROM_ADDRESS` and the signature covers the `List-Unsubscribe` and
`List-Unsubscribe-Post` headers. The external proxy must pass that `POST` through unchanged, without a
redirect (RFC 8058 forbids redirects), a login wall or a bot challenge, since the mail provider's servers send
it without cookies.

Messages carry names, codes and links over the connection to `SMTP_HOST`. The API offers `X25519MLKEM768` first,
but the server decides and .NET does not report the outcome, so choose a provider that negotiates it, with the
same [check](#tls-and-proxy-boundary) plus `-starttls smtp` on port `587`. The API cannot protect the way from
that server to the recipient's mailbox.

## Disposable email domains

The API downloads the disposable email domain list over HTTPS from `raw.githubusercontent.com` 30 seconds
after startup and then daily, so `api` needs outbound HTTPS through the `frontend` network. Without it the
site keeps working: the last valid list stays in `disposable_email_domains` (in `db-data`), or every domain
is accepted if none was ever stored. Restarting `api` forces a new download. Validation and matching rules
are in [SECURITY.md](SECURITY.md#email-abuse-controls).

The source is fixed in code: the `disposable_email_blocklist.conf` file of the
[disposable-email-domains](https://github.com/disposable-email-domains/disposable-email-domains) project, on
its `main` branch. Failures log `DisposableEmailDomainDownloadFailed` and `DisposableEmailDomainListRejected`
(`Warning`, retried hourly) and `DisposableEmailDomainListNotStored` (`Error`); while they repeat, new
disposable domains are not blocked.

## Development overlay

Inside the repository, `docker compose up --build` merges `docker-compose.override.yml`, which:

- builds `api` and `web` from the working tree;
- sets the API to Development and exposes port `5150`;
- adds a Mailpit service publishing SMTP on port `1025` and its inbox UI on port `8025`, and points the SMTP
  connection and sender at it;
- fixes `APP_BASE_URL`, `APP_TIMEZONE`, `DEMO_MODE=true` and every `LEGAL_*` value, so `.env` only needs
  `BOOTSTRAP_ADMIN_EMAIL`;
- exposes PostgreSQL on port `5432` and makes the backend network non-internal;
- disables the API read-only root filesystem in favor of debugger-oriented privileges.

The overlay publishes those ports on `127.0.0.1` only, since the Mailpit inbox shows every login code and
reset link; `web` keeps the base mapping on all IPv4 interfaces. Visual Studio uses the same Compose project
through `backend/docker-compose.dcproj`. In Development the API also writes its log to the console; the
overlay limits that container log to two files of 5 MB.

## Backups

A copy of the volumes holds the personal data of every user, minors included:

- encrypt it before it leaves the server, with a 256-bit symmetric key or a hybrid ML-KEM one: a copy encrypted
  to an RSA or X25519 key alone could be decrypted by a future quantum computer;
- keep `secrets/data_protection_key` in two safe places away from the copies: whoever has both can do what
  [SECURITY.md](SECURITY.md#data-protection) describes, and without the key the data history is lost;
- delete the old ones, since the erasures and retentions of the application do not reach them;
- test a restore with its key: the API refuses to start with another one, and a
  [replaced key](#rotating-the-data-protection-key) is restored as the previous one.

## Upgrading

The production Compose file follows `latest`, which every [release](.github/workflows/README.md#container-publication)
updates for both images. Upgrade with `docker compose pull && docker compose up -d`; the
API applies pending migrations when it starts and nothing reverts them, so [back up](#backups) the volumes and,
separately, `secrets/` first. Then review the output of `docker compose logs api`, the «Diagnóstico» page and
`logs-db` (see [SECURITY.md](SECURITY.md#logging)), and run a smoke test.
