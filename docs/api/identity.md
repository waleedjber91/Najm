# Identity & customer profile API (Phase 1)

Base path: `/api/v1`. Full schemas: Swagger UI at `/swagger` (Development).

## Conventions (all modules)

- **Language:** send `Accept-Language: ar` or `en` (default `en`). Error `title` is localized.
- **Errors:** RFC 7807 problem details with a stable `code`. Branch on `code`, never on `title`.

  ```json
  { "status": 400, "title": "رمز التحقق غير صحيح.", "code": "identity.otp_invalid" }
  ```

  `429` responses include a `Retry-After` header and `retryAfterSeconds`.
  Request-shape errors (missing required fields) use the standard ASP.NET validation format.
- **Enums** are strings (`"Customer"`, `"Employee"`, `"Admin"`).
- **Auth:** `Authorization: Bearer <accessToken>`.

## Sign-in (all apps share one WhatsApp OTP flow)

| App sends `app` | Who can sign in |
|---|---|
| `Customer` (default) | Any valid Jordanian mobile. The account is created on first verification. |
| `Employee` | Existing active employee accounts only (created by admins in a later phase). |
| `Admin` | Existing active admin accounts only. The first admin comes from `Identity:Bootstrap:AdminMobile`. |

For staff apps, `otp/request` returns `202` for unknown numbers too, so staff numbers can't be discovered.
No code is sent in that case.

1. `POST /auth/otp/request` `{ "mobile": "0791234567", "app": "Customer" }` → `202 { expiresInSeconds, resendAfterSeconds }`
   - Accepts `07…`, `+962…`, `00962…` and Arabic-Indic digits. Stored as `+9627XXXXXXXX`.
2. `POST /auth/otp/verify` `{ "mobile", "code", "app" }` → `200`

   ```json
   {
     "accessToken": "…", "accessTokenExpiresAt": "…",
     "refreshToken": "…", "refreshTokenExpiresAt": "…",
     "user": { "id": "…", "mobile": "+962791234567", "role": "Customer", "isNewUser": true }
   }
   ```

   Use `isNewUser` to show the profile/language setup screen.
3. `POST /auth/refresh` `{ "refreshToken" }` → new token pair. **Refresh tokens are single-use.** Replace the
   stored token every time. Reusing an old one signs the user out on all devices.
4. `POST /auth/logout` `{ "refreshToken" }` → `204`.

Access tokens last 15 minutes and refresh tokens 30 days (configurable).

### Error codes

| Code | HTTP | Meaning |
|---|---|---|
| `identity.mobile_invalid` | 400 | Not a valid Jordanian mobile (77/78/79) |
| `identity.otp_invalid` | 400 | Wrong code, or no active code for this number/app |
| `identity.otp_expired` | 400 | Code expired (default 5 min). Request a new one |
| `identity.otp_attempts_exceeded` | 429 | Too many wrong codes (default 5). Request a new one |
| `identity.otp_cooldown` | 429 | Resend too soon (default 60 s) |
| `identity.otp_hourly_limit` | 429 | Too many codes requested for this number this hour (default 5) |
| `identity.otp_delivery_failed` | 503 | Provider failed to deliver. Retry |
| `identity.account_unavailable` | 403 | Account disabled or wrong app |
| `identity.session_invalid` | 401 | Refresh token expired, revoked or reused. Sign in again |

All `/auth` endpoints are also limited per client IP (default 20/min, returns plain `429`).

## Customer profile (`Customer` role)

- `GET /me` → `{ id, mobile, fullName, email, preferredLanguage }`
- `PATCH /me` `{ fullName?, email?, preferredLanguage? }`: omitted fields are unchanged, and `""` clears
  `fullName`/`email`. `preferredLanguage` is `ar` or `en`.

| Code | Meaning |
|---|---|
| `customers.name_invalid` | Name longer than 100 characters |
| `customers.email_invalid` | Invalid email |
| `customers.language_unsupported` | Language not `ar`/`en` |
