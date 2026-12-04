# Employee visits and cash payments API (Phase 5)

Base path `/api/v1`. Conventions (errors, `Accept-Language`, auth) are in [identity.md](identity.md). The booking
object and its statuses are in [bookings.md](bookings.md).

This page covers what happens on the day of a job: the employee's job list, the visit steps, before/after photos,
cash collection with a receipt, and the admin views for checking the cash.

## The visit, step by step

```text
Confirmed ──on-the-way──▶ OnTheWay ──arrive (GPS)──▶ Arrived ──start──▶ ServiceStarted ──complete──▶ Completed
                                                       │   ▲ before photos         ▲ after photos
                                                       └──customer-unavailable──▶ CustomerUnavailable
```

| Step | Endpoint | Allowed when | Checks |
|---|---|---|---|
| On the way | `POST /employee/bookings/{id}/on-the-way` | `Confirmed` | Not earlier than `onTheWayLeadMinutes` before the start (`409 bookings.too_early`, the title gives the time). No other job of this employee is under way (`409 bookings.another_job_active`) |
| Arrived | `POST /employee/bookings/{id}/arrive` `{ latitude, longitude, accuracyMeters }` | `OnTheWay` | Fix required (`400 bookings.gps_required`), accuracy ≤ `maxGpsAccuracyMeters` (`400 bookings.gps_inaccurate`), within `arrivalRadiusMeters` of the booking pin (`400 bookings.too_far`) |
| Start | `POST /employee/bookings/{id}/start` | `Arrived` | At least `minBeforePhotos` before photos (`409 bookings.photos_missing`) |
| Complete | `POST /employee/bookings/{id}/complete` | `ServiceStarted` | At least `minAfterPhotos` after photos (`409 bookings.photos_missing`) |
| Customer unavailable | `POST /employee/bookings/{id}/customer-unavailable` `{ reason }` | `Arrived` | Reason 1–300 characters (`400 bookings.reason_required`). Ends the visit without payment |

Every step returns the employee job (below). Common errors: `403 bookings.not_an_employee` (the account is not an
active employee), `404 bookings.not_found` (not this employee's job), `409 bookings.step_not_allowed` (wrong status;
reload), `409 bookings.job_needs_attention` (operations is re-planning the job) and `409 bookings.concurrent_change`.

Arrival also sets `onTheWayAt` if the employee skipped "On the way". The GPS check (fix, accuracy, distance) is
stored with the booking and shown to admins.

## Employee app

All endpoints need an employee sign-in (`"app": "Employee"`).

| Endpoint | Notes |
|---|---|
| `GET /employee/me` | `{ id, userId, employeeCode, fullName, mobile, isActive }` |
| `GET /employee/shifts?from=&to=` | Own shifts; defaults to now through the next 14 days |
| `GET /employee/bookings?date=` | Jobs of a local date (default today), plus jobs still under way from earlier days. Ordered by start |
| `GET /employee/bookings/{id}` | The employee job |

List item:

```json
{
  "id": "…", "reference": "NMWBMJPZ",
  "startsAt": "2026-12-04T16:00:00+03:00", "endsAt": "2026-12-04T16:45:00+03:00",
  "status": "Confirmed", "paymentStatus": "Unpaid", "amountDue": 7.5,
  "plateNumber": "12-34567", "vehicle": "Toyota Corolla", "package": "Express Wash",
  "serviceArea": "Abdoun", "address": "Abdoun Circle 7", "latitude": 31.95, "longitude": 35.875,
  "needsAttention": false
}
```

Employee job:

```json
{
  "job": { /* the booking object, including onTheWayAt, arrivedAt, serviceStartedAt, completedAt */ },
  "customer": { "name": "Rana Haddad", "mobile": "+962791230001" },
  "needsAttention": false,
  "canSetOffFrom": "2026-12-04T13:00:00+03:00",
  "requirements": { "minBeforePhotos": 2, "minAfterPhotos": 2, "maxPhotosPerKind": 10, "arrivalRadiusMeters": 100, "maxGpsAccuracyMeters": 50 },
  "arrival": { "latitude": 31.9502, "longitude": 35.875, "accuracyMeters": 7, "distanceMeters": 22, "overridden": false, "overrideReason": null },
  "photos": [ /* see Photos */ ]
}
```

`customer` is `null` until `contactVisibleBeforeMinutes` before the start, and again once the job has ended.

### Photos

`POST /employee/bookings/{id}/photos` as `multipart/form-data`:

| Field | Required | Notes |
|---|---|---|
| `file` | yes | JPEG, PNG, HEIC or WebP, checked by content (`400 bookings.photo_invalid`). At most `maxPhotoSizeMb` (`400 bookings.photo_too_large`) |
| `kind` | yes | `Before` (while `Arrived`) or `After` (while `ServiceStarted`). Otherwise `409 bookings.photo_stage_closed` |
| `capturedAt` | no | When the photo was taken; defaults to upload time |
| `latitude`, `longitude`, `accuracyMeters` | no | Where it was taken. Admins see the distance from the booking pin |

`201` with the photo. At most `maxPhotosPerKind` of each kind (`409 bookings.photo_limit`).
`DELETE /employee/bookings/{id}/photos/{photoId}` removes one while its stage is still open (`204`).

```json
{ "id": "…", "kind": "Before", "url": "/api/v1/files/bookings/…/….jpg?expires=…&sig=…",
  "capturedAt": "…", "uploadedAt": "…", "latitude": 31.9501, "longitude": 35.875, "accuracyMeters": 6, "distanceMeters": 11 }
```

`url` is a **signed link that expires after 30 minutes**. It needs no `Authorization` header, so it can go straight
into an image view. Prefix it with the API origin. Load the job again for fresh links.

The employee app opens the camera only; it offers no gallery, so photos are taken on site.

### Cash

`POST /employee/bookings/{id}/cash-payment` `{ "amount": 7.5 }` with an `Idempotency-Key` header (a new UUID per
payment, reused when retrying after a network error).

- Allowed while `Arrived`, `ServiceStarted` or `Completed`, and only once (`409 payments.not_collectable`,
  `409 payments.already_paid`).
- `amount` must equal the booking total (`400 payments.amount_mismatch`; the title states the amount due).
- `201` with `{ payment, receipt }`. A retry with the same key returns the same result with `200`.
- The booking becomes `paymentStatus: "Paid"`.

Receipt (also what the customer sees):

```json
{
  "receiptNumber": "R261204-7DUTN", "bookingReference": "NMWBMJPZ",
  "amount": 7.5, "currency": "JOD", "method": "Cash", "paidAt": "2026-12-04T16:31:00+03:00",
  "lines": [ { "name": "Express Wash", "price": 7.5 } ],
  "collectedBy": "Waleed Washer", "voided": false
}
```

## Customer app

| Endpoint | Notes |
|---|---|
| `GET /me/bookings/{id}/photos` | Before/after photos of the customer's booking (signed links) |
| `GET /me/bookings/{id}/receipt` | The receipt. `404 payments.receipt_not_found` until paid. A voided payment's receipt shows `voided: true` |

The booking object carries the visit times (`onTheWayAt`, `arrivedAt`, `serviceStartedAt`, `completedAt`), so the
app can show progress.

## Admin

| Endpoint | Notes |
|---|---|
| `GET /admin/bookings/{id}` | Now also returns `arrival` and `photos` |
| `POST /admin/bookings/{id}/arrival-override` | `{ reason }`. Confirms arrival when the employee's GPS fails. Allowed while `Confirmed` or `OnTheWay` and not flagged. Stored as `overridden: true` |
| `POST /admin/bookings/{id}/cancel` | Now also allowed while `OnTheWay` or `Arrived` |
| `GET /admin/payments/cash` | Filters: `from`, `to` (local dates), `employeeId`, `status` (`Confirmed`/`Voided`), `bookingId`, `page`, `pageSize`. `{ items, total, page, pageSize, totals }`. `totals` (`confirmedCount`, `confirmedAmount`, `voidedCount`) ignore the `status` filter |
| `GET /admin/payments/cash/summary?from=&to=` | For handover and reconciliation: `{ from, to, totals, byEmployee: [{ employee, employeeId, count, amount }], byDate: [{ date, count, amount }] }`. Confirmed payments only |
| `POST /admin/payments/{id}/void` | `{ reason }`. Cancels a payment recorded by mistake: the booking goes back to `Unpaid`, the receipt is marked voided, and an adjustment keeps the audit trail. `409 payments.already_voided` |
| `POST /admin/bookings/{id}/cash-payment` | `{ amount, reason }`. Records cash on the assigned employee's behalf (for example, when their phone died). Same rules as the employee endpoint |
| `GET /admin/service-settings` / `PUT` | Visit rules (below). `400 bookings.service_settings_invalid` when out of range |

Cash records are never deleted. A void keeps the original record, who voided it, when and why.

### Visit rules (service settings)

| Setting | Default | Range |
|---|---|---|
| `arrivalRadiusMeters` | 100 | 20–2000 |
| `maxGpsAccuracyMeters` | 50 | 5–500 |
| `minBeforePhotos` / `minAfterPhotos` | 2 / 2 | 0–10 |
| `maxPhotosPerKind` | 10 | 1–20, and at least both minimums |
| `maxPhotoSizeMb` | 10 | 1–25 |
| `onTheWayLeadMinutes` | 180 | 0–720 |
| `contactVisibleBeforeMinutes` | 120 | 0–1440 |

## File storage

Photos are stored privately and are served only through signed, expiring links (`/api/v1/files/...`).

| Setting | Development | Other environments |
|---|---|---|
| `Storage:Local:RootPath` | `App_Data/files` under the API's content root | a persistent volume path |
| `Storage:UrlSigningKey` | random per process if unset (links reset on restart) | **required**, ≥ 32 chars |

Production should move to object storage (S3-compatible). The `IFileStorage` interface is the only thing to replace.
