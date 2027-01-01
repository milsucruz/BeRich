# Spec 01: Foundation

**Status:** done · **Depends on:** Docker Desktop or OrbStack, from step 2 on

## Goal
A backend that starts, authenticates the user and rejects unwanted access, ready to receive the Spending area.

## Scope
**Includes:** solution, database, sign-in with 2FA, errors, idempotency, auditing, health, OpenAPI, tests and CI.

**Does not include:** accounts, transactions, money, AI, frontend and hosting.

## Requirements

### Solution
- ✅ **B1.** Four projects in `src/` and three in `tests/`, following the [architecture](../architecture.md).
- ✅ **B2.** SDK pinned in `global.json`, packages centralized in `Directory.Packages.props`, nullable enabled and warnings as errors.
- ✅ **B3.** Architecture tests check the dependencies between layers. Rules between areas are added in the stage where each area is created.

### Database
- ✅ **B4.** PostgreSQL 18 starts with `docker compose up -d`, reachable only on `127.0.0.1`. The passwords live in a `.env` outside Git, with a `.env.example` as a template.
- ✅ **B5.** Two users: `berich_migrator`, owner of the objects, and `berich_app`, used by the API. The AI user is created in stage 6.
- ✅ **B6.** Migrations are applied by a command. The API never changes the database on startup.
- ✅ **B7.** `berich_app` cannot create or change tables, and can only insert into and read `audit_log`.

### Access
- ✅ **B8.** There is no sign-up through the API. Only one user can exist.
- ✅ **B9.** The password has at least 12 characters and is typed without being shown. It is never passed as an argument. *(Hidden typing is checked by hand on a terminal; the rest by tests.)*
- ✅ **B10.** After 5 failures in a row, access is locked for 15 minutes. The response does not reveal whether the user exists or is locked.
- ✅ **B11.** Sign-in accepts up to 10 attempts per minute per IP.
- ✅ **B12.** Outside the local environment, only users with 2FA enabled can sign in.
- ✅ **B13.** The session expires after 8 hours without use. Resetting the password or 2FA ends open sessions within 5 minutes.
- ✅ **B14.** Every request that changes data requires a CSRF token, sign-in included.

### Common behavior
- ✅ **B15.** Every error uses `ProblemDetails` with `code` and `traceId`. Unexpected errors expose no internal details.
- ✅ **B16.** `Idempotency-Key` is a UUID. The key and the response are saved in the same transaction as the operation. Failures are not saved.
- ✅ **B17.** Sign-in, failure, lockout, sign-out and user commands are audited, without passwords or codes.
- ✅ **B18.** Logs in JSON, with route, duration, status and `traceId`, without request body, cookies or email.
- ✅ **B19.** The application generates the OpenAPI document of the routes under `/api/v1`, with their responses, session, CSRF token and idempotency key. It is served only in the local environment, with Swagger UI to browse it.

## Contracts

| Route | Input | Success | Errors |
|---|---|---|---|
| `GET /api/v1/auth/csrf` | None | `200` `{ "token": "…" }` | None specific |
| `POST /api/v1/auth/login` | `email`, `password`, `code?` | `204` and cookie | `400`, `401`, `403`, `413`, `415`, `429` |
| `POST /api/v1/auth/logout` | None | `204` | `400`, `401` |
| `GET /api/v1/auth/me` | None | `200` `{ "email": "…", "twoFactorEnabled": true }` | `401` |
| `GET /health` | None | `200` | `503` with `service.unavailable`, without a database |
| `GET /openapi/v1.json` | None | `200` and the document | `404` outside the local environment |
| `GET /swagger` | None | Swagger UI | `404` outside the local environment |

The CSRF token goes in the `X-CSRF-TOKEN` header and must be requested again after sign-in.

| `code` | Status | When |
|---|---|---|
| `validation.failed` | 400 | Invalid format. With errors per field when the body could be read; without them when it could not |
| `validation.failed` | 413, 415 | Body too large, or with a content type that is not JSON |
| `auth.csrf_invalid` | 400 | Missing or invalid token |
| `auth.required` | 401 | No session |
| `auth.invalid_credentials` | 401 | Wrong email, password or code, or locked access |
| `auth.two_factor_required` | 401 | Correct password, no code |
| `auth.two_factor_setup_required` | 403 | 2FA disabled outside the local environment |
| `idempotency.key_required` | 400 | Missing or invalid key |
| `idempotency.key_reused` | 409 | Same key with different content |
| `not_found` | 404 | No route matches the request |
| `method_not_allowed` | 405 | The route exists but not for this method |
| `service.unavailable` | 503 | `/health` cannot reach the database |
| `rate_limit.exceeded` | 429 | Limit reached |
| `unexpected` | 500 | Unexpected failure |

## Commands

Run with `dotnet run --project src/BeRich.Api -- <command>`:

| Command | Effect |
|---|---|
| `db migrate` | Applies the migrations |
| `user create` | Asks for the email and the password; refuses if a user already exists |
| `user reset-password` | Asks for the new password, changes it and ends the sessions |
| `user enable-2fa` | Generates a new authenticator key, shows it and enables 2FA after validating a code. Running it again resets 2FA and ends the sessions |

Passwords are asked twice, without being shown. The local environment is `ASPNETCORE_ENVIRONMENT=Development`.

## Details of B16 and B17

**Idempotency**
- Only endpoints that declare it require `Idempotency-Key`: in this stage, the test endpoint; from stage 2 on, every `POST` that moves money.
- The session and the CSRF token are checked before the key, so a repeated request never skips them.
- `request_hash` is the SHA-256 of the method, the path with its query and the body bytes.
- Only `2xx` responses are saved. Any other response, or an exception, undoes the operation and the key, so the same key can be tried again.
- A request whose key is still in progress waits for the first one, then gets its saved response, or runs if the first one failed.
- The same key with another body or on another endpoint gets `409` with `idempotency.key_reused`.
- A repeated request gets the saved status and body, not the headers.
- Keys are kept for now; a cleanup comes when there is a reason for it.

**Auditing**

| Event | `action` | `actor` | `changes` |
|---|---|---|---|
| Sign-in | `auth.sign_in` | user id | `{}` |
| Failed sign-in | `auth.sign_in_failed` | user id, or `anonymous` for an unknown email | `{ "reason": … }`: `unknown_user`, `wrong_password`, `code_missing`, `wrong_code`, `locked_out` or `two_factor_setup_required` |
| The failure that locks access | `auth.locked_out`, after its `auth.sign_in_failed` | user id | `{}` |
| Sign-out | `auth.sign_out` | user id | `{}` |
| `user create`, `reset-password`, `enable-2fa` that change something | `user.created`, `user.password_reset`, `user.two_factor_enabled` | `server_command` | `{}` |

`entity` is `user` and `entity_id` is the user id, empty when unknown. Never recorded: passwords, codes, the authenticator key or the email typed in a failed sign-in.

## Tables
Schema `app`: Identity tables, `audit_log` and `idempotency_keys`, as described in the [database](../database.md).

## Acceptance criteria

| # | Given | When | Then |
|---|---|---|---|
| ✅ 1 | An empty database | I apply the migrations | Tables are created, and repeating the command changes nothing |
| ✅ 2 | No session | I call `/auth/me` | I get `401` with `auth.required` |
| ✅ 3 | A user without 2FA, local environment | I sign in with the correct password | I get the cookie, and `/auth/me` answers |
| ✅ 4 | A user with 2FA | I sign in without a code | I get `auth.two_factor_required` and no cookie |
| ✅ 5 | A user without 2FA, outside the local environment | I sign in with the correct password | I get `403` and no cookie |
| ✅ 6 | 5 failures in a row | I sign in with the correct password | I get `auth.invalid_credentials` |
| ✅ 7 | No CSRF token | I sign in or sign out | I get `auth.csrf_invalid` |
| ✅ 8 | A user already exists | I run `user create` | The command refuses |
| ✅ 9 | An open session | I reset the password | The session stops working within 5 minutes |
| ✅ 10 | A finished operation | I repeat it with the same key and content | I get the same response, and it does not run again |
| ✅ 11 | A finished operation | I reuse the key with other content | I get `409` |
| ✅ 12 | Two simultaneous requests with the same key | Both finish | The operation happened once |
| ✅ 13 | Connected as `berich_app` | I try to create a table or change `audit_log` | The database refuses |
| ✅ 14 | The database is down | I call `/health` | I get `503`, without details |
| ✅ 15 | A forbidden reference between layers | I run the tests | The architecture test fails |

Idempotency is tested with an endpoint that only exists in the tests.

## Build order

| Step | Delivers | Requirements | Status |
|---|---|---|---|
| 1 | Solution, standards and architecture tests | B1 to B3 | ✅ Done |
| 2 | Compose, database users and first migration | B4 to B7 | ✅ Done |
| 3 | Errors, logs and `/health` | B15, B18 | ✅ Done |
| 4 | User commands, sign-in, CSRF and 2FA | B8 to B14 | ✅ Done |
| 5 | Auditing and idempotency | B16, B17 | ✅ Done |
| 6 | CI with build, formatting, tests, vulnerable packages and secret scanning | All | ✅ Done |

## Done when
- ✅ The 15 criteria have passing automated tests.
- ✅ A fresh clone runs by following the README alone.
- ✅ CI passes on the main branch.

## Decisions
- CI runs on GitHub Actions, on every pull request and on every push to `main`.
- The OpenAPI document leaves out `/health`, which is not part of the API under `/api/v1`.
