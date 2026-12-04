# Admin operations: attendance, reports, exports, audit log, branding (Phase 7)

Base path `/api/v1`. Conventions (errors, `Accept-Language`, auth) are in [identity.md](identity.md). Everything
here except `GET /branding` needs an **Admin** token.

Dates are business (Amman) dates, `YYYY-MM-DD`. Times in responses carry the Amman offset (`+03:00`).

## Date ranges

Reports, histories and exports take `from` and `to` (both inclusive):

- Only `from` means that one day. Nothing means today.
- At most **93 days**, and `from` must not be after `to`. Otherwise `400 common.date_range_invalid`.

## Attendance

Attendance is kept **per shift** by an admin; employees do not clock in. Cancelled shifts are not listed.

| Status | Meaning | Actual times |
|---|---|---|
| `Present` | Worked the shift | optional |
| `Late` | Started late | optional (`lateMinutes` is computed from `actualStart`) |
| `Absent` | Did not come | not allowed |
| `Excused` | Approved absence (sick leave, emergency) | not allowed |

Rules:

- Before a shift starts, only `Excused` can be recorded (`400 employees.attendance_not_started`).
- Actual times must be within 6 hours of the shift, not in the future, and the end must be after the start
  (`400 employees.attendance_invalid`).
- Changing a recorded entry is an **adjustment**. It needs a `reason` of up to 200 characters
  (`400 employees.adjustment_reason_required`). The record keeps the count and the last reason. Every change is
  also in the audit log, with its reason.
- `409 employees.shift_cancelled` for a cancelled shift. `409 employees.concurrent_change` when two admins save
  the same shift at once: reload and retry.

| Endpoint | Notes |
|---|---|
| `GET /admin/attendance?date=` | Daily sheet (default today): `{ date, counts, shifts[] }` |
| `GET /admin/employees/{employeeId}/attendance?from&to` | One employee's history: `{ from, to, counts, shifts[] }` |
| `PUT /admin/employees/{employeeId}/attendance/{shiftId}` | Record or adjust: `{ status, actualStart?, actualEnd?, notes?, reason? }` |
| `GET /admin/attendance/export?from&to` | CSV, all employees |

Each row:

```json
{
  "shiftId": "…", "employeeId": "…", "employeeCode": "W-01", "employeeName": "Ahmad",
  "shiftStartsAt": "2035-02-03T10:00:00+03:00", "shiftEndsAt": "2035-02-03T18:00:00+03:00",
  "status": "Late", "actualStart": "2035-02-03T10:25:00+03:00", "actualEnd": null,
  "lateMinutes": 25, "notes": null, "adjustmentReason": null, "adjustments": 0,
  "updatedAt": "2035-02-03T19:00:00+03:00"
}
```

`status` is `null` until recorded. `counts` is `{ shifts, recorded, present, late, absent, excused }`.

## Operations report

`GET /admin/reports/operations?from&to` gives the totals, then the same figures by day, by employee, by service
area and by package:

```json
{
  "from": "2035-02-01", "to": "2035-02-07",
  "totals": {
    "key": "total", "name": "Total", "bookings": 42, "completed": 35, "cancelled": 4,
    "customerUnavailable": 1, "open": 2, "revenue": 280.5, "discounts": 6.75, "collected": 271.0,
    "ratings": 20, "averageRating": 4.6, "averageTicket": 8.014, "completionRate": 83.3
  },
  "byDay": [ … ], "byEmployee": [ … ], "byArea": [ … ], "byPackage": [ … ]
}
```

- A booking counts on the day it is **scheduled**, not the day it was made.
- `revenue` and `discounts` count **completed** bookings only. `collected` is the cash marked paid, whatever
  the status. Cash per handover is on the cash summary ([employee-and-payments.md](employee-and-payments.md)).
- `open` counts bookings not yet completed, cancelled or marked customer-unavailable.
- `byDay` has one line per day in the range, including empty days. `key` is the date, the employee id, the
  area id or the package id. `name` is in the request language.

## CSV exports

The files are UTF-8 with a byte-order mark, so Excel shows Arabic correctly. Times are in Amman time
(`YYYY-MM-DD HH:mm`) and amounts have 3 decimals. Text that starts like a formula (`= + - @`) is prefixed with
`'` so a spreadsheet never runs it.

| Endpoint | Rows |
|---|---|
| `GET /admin/reports/operations/export?from&to` | The report: `Total`, then each `Day`, `Employee`, `Area` and `Package` |
| `GET /admin/bookings/export?from&to&status&employeeId&customerId&needsAttention&search` | One per booking (same filters as the bookings list; at most 20,000) |
| `GET /admin/payments/cash/export?from&to&employeeId` | One per cash payment, confirmed and voided |
| `GET /admin/attendance/export?from&to` | One per shift |

## Audit log

Every **successful** admin write is recorded automatically: any `POST`, `PUT`, `PATCH` or `DELETE` under
`/api/v1/admin/`. Rejected requests changed nothing, so they are not recorded. Price quotes are not recorded
either. Entries cannot be changed or deleted.

Each entry has the actor (user id and mobile), the action (`Coupons.Create`, `Attendance.Record`, …), the
area (`entityType`), the record id, the method, path and status, the reason when one was given, the IP address,
and the request (`details`, JSON). Tokens, secrets, passwords, OTPs and gate codes are replaced by
`[redacted]`, and long text is cut.

| Endpoint | Notes |
|---|---|
| `GET /admin/audit-events?from&to&actorId&entityType&entityId&search&page=1&pageSize=50` | Newest first. `search` matches action, path, reason, actor mobile or record id. `{ items, total, page, pageSize }` |
| `GET /admin/audit-events/entity-types` | Values seen so far, for the filter |

## Branding

The product name, main colour, logo and default language, so the temporary name can change without a release.

| Endpoint | Notes |
|---|---|
| `GET /branding` | **Public**, cacheable for 5 minutes. The apps read it at start-up |
| `GET /admin/branding` | Same body |
| `PUT /admin/branding` | `{ appName: { en, ar }, primaryColor, logoUrl, defaultLanguage }` |

```json
{ "appName": { "en": "Najm", "ar": "نجم" }, "primaryColor": "#0B5FFF", "logoUrl": null,
  "defaultLanguage": "ar", "updatedAt": null }
```

Rules (otherwise `400 administration.branding_invalid`):

- Names: 1–40 characters each.
- Colour: `#RRGGBB` (stored upper-case).
- Logo: an `https` URL (up to 500 characters) or `null`.
- Default language: `ar` or `en`.

The defaults apply until an admin saves. `defaultLanguage` is used on first start, until the user chooses a
language.

How each client applies it:

- **Admin site:** the name (header, sign-in, tab title) and colour change immediately after saving.
- **Apps:** they read it each time they start. If the server cannot be reached, they keep the built-in defaults.

## Customer accounts

| Endpoint | Notes |
|---|---|
| `POST /admin/customers/{id}/deactivate` | `{ reason }` is required (up to 300 characters, `400 customers.reason_required`). `204` |
| `POST /admin/customers/{id}/activate` | `204` |

A deactivated customer cannot sign in or refresh a session. The OTP request still answers `202`, so mobile numbers
cannot be probed, and the code is then rejected as invalid. Their open bookings are **not** changed: cancel
them separately if needed. The reason is in the audit log.
