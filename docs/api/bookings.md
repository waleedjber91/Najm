# Bookings API (Phases 4–6)

Base path `/api/v1`. Conventions (errors, `Accept-Language`, auth) are in [identity.md](identity.md); times and
time zone rules are in [employees-scheduling.md](employees-scheduling.md).

A booking is **one vehicle, one appointment, one employee**. Booking several vehicles in one checkout creates
one booking per vehicle, linked by a shared `groupId`. A booking is confirmed as soon as it is created; payment
is cash on completion (`paymentStatus: "Unpaid"` until then).

Each booking stores a **snapshot** of the vehicle, location, service names, prices and durations as they were at
booking time. Later catalog or address edits do not change existing bookings.

## Customer app

### Create bookings

`POST /bookings` (customer sign-in). Send an `Idempotency-Key` header with a new UUID per checkout. If the
request is retried with the same key, the original bookings come back with `200` and nothing is booked twice.

```json
{
  "location": { "addressId": "…" },
  "items": [
    { "vehicleId": "…", "packageId": "…", "extraIds": ["…"], "startsAt": "2026-12-05T10:00:00+03:00" },
    { "vehicleId": "…", "packageId": "…", "extraIds": [], "startsAt": "2026-12-05T10:00:00+03:00" }
  ],
  "notes": "Ring the bell twice",
  "couponCode": "SUMMER-25"
}
```

- `location` is either a saved `addressId`, or `latitude` + `longitude` (GPS or map pin). Both forms accept
  optional `notes`.
- `items` holds 1–5 different vehicles from the customer's account. Items may share a start time or use
  different ones. Get start times from `GET /availability` for each vehicle's category.
- The request is **all or nothing**. If any vehicle cannot be staffed, nothing is booked and the response says
  which vehicle failed.
- `couponCode` is optional and applies to the whole checkout. The discount is split across the bookings. Coupon
  errors (`promotions.*`) book nothing; see [notifications-promotions-ratings.md](notifications-promotions-ratings.md#coupons).

`201` (new) or `200` (replayed):

```json
{ "groupId": "…", "bookings": [ /* booking, see below */ ] }
```

| Error | Status | When |
|---|---|---|
| `bookings.items_invalid` | 400 | 0 or more than 5 items, or the same vehicle twice |
| `bookings.vehicle_not_found` / `bookings.address_not_found` | 400 | Not in this customer's account |
| `bookings.location_required` | 400 | Neither an address nor coordinates were given |
| `bookings.location_not_covered` | 400 | Outside every active service area |
| `catalog.package_unavailable` / `catalog.extra_unavailable` | 400 | Inactive, or not priced for the vehicle category |
| `scheduling.date_out_of_range` | 400 | Before today or beyond the booking horizon |
| `bookings.notes_too_long` / `bookings.idempotency_key_invalid` | 400 | Notes over 500 characters; key not 1–100 characters |
| `bookings.slot_unavailable` | 409 | The slot was taken or is not a published slot time (single vehicle). Show availability again |
| `bookings.item_unavailable` | 409 | Vehicle *n* of a multi-vehicle request could not be staffed. The title names it |

### Price quote

`POST /bookings/quote` (customer sign-in) prices a checkout before booking, with an optional coupon. No time is
needed and nothing is reserved:

```json
{ "items": [ { "vehicleId": "…", "packageId": "…", "extraIds": [] } ], "couponCode": "SUMMER-25" }
```

```json
{
  "items": [
    { "vehicleId": "…", "lines": [ { "kind": "Package", "itemId": "…", "name": "Express Wash", "price": 7.5, "durationMinutes": 45 } ],
      "durationMinutes": 45, "subtotal": 7.5, "discount": 0.75, "total": 6.75 }
  ],
  "subtotal": 7.5,
  "discount": 0.75,
  "total": 6.75,
  "couponCode": "SUMMER-25"
}
```

Coupon checks run again when booking, because limits may be reached in between. Admins use
`POST /admin/bookings/quote` with an extra `customerId`.

### The booking object

```json
{
  "id": "…",
  "reference": "JZDPFHH4",
  "groupId": "…",
  "status": "Confirmed",
  "paymentStatus": "Unpaid",
  "startsAt": "2026-12-05T10:00:00+03:00",
  "endsAt": "2026-12-05T10:45:00+03:00",
  "durationMinutes": 45,
  "totalPrice": 7.5,
  "vehicle": { "id": "…", "plateNumber": "12-34567", "year": 2021, "category": "Sedan", "make": "Toyota", "model": "Corolla", "color": "White" },
  "location": {
    "latitude": 31.95, "longitude": 35.875, "serviceAreaId": "…", "serviceArea": "Abdoun",
    "addressId": "…", "label": "Home", "street": "Abdoun Circle", "buildingNumber": "7", "floor": "2",
    "apartment": null, "landmark": "Near the bakery", "accessInstructions": null, "gateCode": null,
    "parkingDetails": null, "notes": null
  },
  "lines": [
    { "kind": "Package", "itemId": "…", "name": "Express Wash", "price": 7.5, "durationMinutes": 45 }
  ],
  "notes": null,
  "canChange": true,
  "changeDeadline": "2026-12-05T08:00:00+03:00",
  "createdAt": "…",
  "cancelledAt": null,
  "onTheWayAt": null,
  "arrivedAt": null,
  "serviceStartedAt": null,
  "completedAt": null,
  "subtotal": 7.5,
  "discount": 0,
  "couponCode": null
}
```

`totalPrice` is what the customer pays: `subtotal` (the lines) minus this booking's share of the coupon
`discount`.

`reference` is an 8-character code to read out to support. Names follow `Accept-Language`.

`status` is one of: `Confirmed`, `OnTheWay`, `Arrived`, `ServiceStarted`, `Completed`, `Cancelled`, or
`CustomerUnavailable`. The employee moves the booking through the visit statuses; `onTheWayAt`, `arrivedAt`,
`serviceStartedAt` and `completedAt` record when. See [employee-and-payments.md](employee-and-payments.md) for the
visit, photos and the cash receipt (`GET /me/bookings/{id}/photos`, `GET /me/bookings/{id}/receipt`).

`canChange` says whether the app should offer cancel and reschedule. `changeDeadline` is the last moment
self-service is allowed; after it, show "contact us".

### List, view, cancel, reschedule

| Endpoint | Notes |
|---|---|
| `GET /me/bookings?scope=upcoming` | Bookings that are confirmed and not yet over, or currently under way, soonest first (max 100). `scope=past` returns completed, cancelled and customer-unavailable bookings, and confirmed ones whose time has passed, newest first |
| `GET /me/bookings/{id}` | `404 bookings.not_found` if it is not this customer's |
| `POST /me/bookings/{id}/cancel` | `{ "reason": "optional" }` → the booking. Frees the slot |
| `POST /me/bookings/{id}/reschedule` | `{ "startsAt": "…", "reason": "optional" }` → the booking. Use a slot from `GET /availability` |
| `POST /me/bookings/{id}/rating` / `GET …/rating` | Rate a completed booking (1–5, optional comment), once; see [ratings](notifications-promotions-ratings.md#ratings) |

Cancel and reschedule are allowed while the booking is `Confirmed` and more than the cutoff (default 2 hours,
admin setting `customerChangeCutoffMinutes`) remains before the start. Otherwise they return
`409 bookings.change_window_closed`, with a title telling the customer to contact support.

Rescheduling is atomic. If the new time cannot be staffed (`409 bookings.slot_unavailable`), the booking keeps its
old time and employee. The new time may go to a different employee.

Other errors: `409 bookings.not_changeable` (already cancelled or in service), `409 bookings.concurrent_change`
(changed at the same moment elsewhere; reload and retry).

## Admin

All endpoints need an admin sign-in. Admins are **not** bound by the customer cutoff or by the slot grid
(`startsAt` can be any minute in the future). Shifts, other jobs, travel time and buffers still apply.

| Endpoint | Notes |
|---|---|
| `GET /admin/bookings` | Filters: `from`, `to` (local dates, inclusive), `status`, `employeeId`, `customerId`, `needsAttention=true`, `search` (reference, plate, or customer mobile digits), `page`, `pageSize` (max 200). Ordered by start time |
| `GET /admin/bookings/summary?date=` | `{ date, total, byStatus: { "Confirmed": 3, … }, needsAttention }`. `date` defaults to today; `needsAttention` counts all upcoming flagged bookings |
| `GET /admin/bookings/{id}` | The booking plus customer, employee, attention flag, cancellation reason, status history, assignment history, the arrival GPS check (`arrival`) and before/after `photos` |
| `POST /admin/bookings` | Book for a customer: `{ customerId, location, items, notes }`, same rules as the app. Supports `Idempotency-Key` |
| `POST /admin/bookings/{id}/assign` | `{ "employeeId": "…" or null, "reason": "optional" }`. `null` picks automatically. Clears "needs attention" |
| `POST /admin/bookings/{id}/reschedule` | `{ "startsAt", "reason" }`. Same atomic behaviour as the customer reschedule |
| `POST /admin/bookings/{id}/cancel` | `{ "reason" }`. Allowed while `Confirmed`, `OnTheWay` or `Arrived`. Assign and reschedule stay `Confirmed`-only |
| `POST /admin/bookings/{id}/arrival-override` | `{ "reason" }`. Confirms arrival when the employee's GPS fails; see [employee-and-payments.md](employee-and-payments.md) |

Assign errors: `400 bookings.employee_not_found` (unknown or inactive), and
`409 bookings.employee_cannot_take` (off shift, unavailable, overlapping, or too far from neighbouring jobs).
With automatic assignment, the error is `409 bookings.slot_unavailable` when nobody can take the job.

### When an employee becomes unavailable

Editing or cancelling a shift, adding unavailability, or deactivating an employee re-plans that employee's
upcoming confirmed bookings in the same transaction:

1. Each booking that no longer fits is offered to another employee at the **same time**. If one can take it,
   it is reassigned. The history records `Reassigned` by `System`, with the reason (for example `employee_unavailable`).
2. Otherwise the booking keeps its time but loses its employee, and it is flagged: `needsAttention: true`,
   with `attentionReason` set to `shift_changed`, `shift_cancelled`, `employee_unavailable` or
   `employee_deactivated`.

The roster endpoint's response reports the counts (`affectedReservations`, `reassigned`, `needsAttention`).
An admin resolves a flagged booking by assigning, rescheduling or cancelling it.

### History

`statusHistory`: `{ from, to, actorRole, actorUserId, reason, at }`.

`assignmentHistory`: `{ kind, fromEmployee, toEmployee, fromStartsAt, toStartsAt, actorRole, actorUserId, reason, at }`.
`kind` is one of `Assigned`, `Reassigned`, `Rescheduled`, `Flagged` or `Released`. `actorRole` is one of
`Customer`, `Admin`, `Employee` or `System`.

## Admin: customers

| Endpoint | Notes |
|---|---|
| `GET /admin/customers?search=` | By mobile digits (a local `07…` number works) or name. Without `search`, the newest customers. Max 50 |
| `GET /admin/customers/{id}` | `{ id, mobile, fullName, preferredLanguage, isActive, createdAt, vehicles, addresses }`. `404 customers.not_found` |
