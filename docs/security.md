# Security

## Access
- ASP.NET Core Identity, with a single user and public sign-up disabled. A server command creates the user, enables 2FA and resets the password.
- Session in an `HttpOnly`, `Secure`, `SameSite=Strict` cookie. No tokens in `localStorage`.
- CSRF token on every request that changes data.
- 2FA through an authenticator app, mandatory outside the local environment.
- Temporary lockout after 5 failures, and rate limiting on sign-in.
- Sign-in attempts run one at a time, through a database lock, so simultaneous guesses are each counted. An attempt that started finishes even if the client disconnects. Accepted cost: under a flood of attempts, sign-ins wait in line, and may fail after the database command timeout. Revisit when hosting is chosen.
- React and API on the same domain; CORS disabled by default.

## Data
- HTTPS mandatory outside the local environment, with HSTS.
- Secrets in `user-secrets` on the Mac, and in variables or a vault when hosted. Never in Git.
- The system does not store bank passwords, card numbers, CPF or account numbers.
- Encrypted disk and backups. Daily backup, with a tested restore before using real data.
- People in loans: keep only a name and an optional contact.

## Database
- Three PostgreSQL users: migrations; API, with fewer permissions; and AI read access, restricted to the views in the `ai` schema.
- The API cannot run `DELETE` on `transactions` and `entries`.
- `UPDATE` is only granted on `description` and `notes` in `transactions`, and `category_id` in `entries`.
- `audit_log` only accepts inserts and reads.

## File input
- 5 MB limit for OFX and CSV, 10 MB for images.
- Format checked by content, not only by extension.
- Parsing without DTDs or external entities.
- The file is discarded after reading; its hash and items are kept.

## AI
The AI does not write transactions, does not reach the internet and only reads its own views. Threats, controls and tests are in [AI security](ai-security.md).

## Logs
- Record route, duration, error code and IDs.
- Never record amounts, descriptions, names, chat messages or cookies.

## CI checks
- Vulnerable dependency analysis and secret scanning.
- Tests for anonymous access, CSRF, repeated `Idempotency-Key` and database permissions.

## Public demo
Separate installation and database, with fictional data only, restored every day. It has its own AI key, with a spending limit, and only answers predefined questions.
