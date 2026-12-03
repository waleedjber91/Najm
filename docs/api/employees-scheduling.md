# Employees, shifts & availability API (Phase 3)

Base path `/api/v1`. Conventions (errors, `Accept-Language`, auth) are in [identity.md](identity.md).

**Time zone.** Business times are Amman local time (`Asia/Amman`, UTC+3). Send date-times with an offset,
e.g. `2026-12-05T10:00:00+03:00`. Responses always use the +03:00 offset. Dates such as `date=2026-12-05` are
local business dates.

## Availability (customer app, no sign-in needed)

`GET /availability?date=&latitude=&longitude=&vehicleCategoryId=&packageId=[&extraIds=…&extraIds=…]`

Returns the appointment start times that can be staffed **right now** for this location and service. Slots are
advisory: the booking request checks them again and may answer `409 bookings.slot_unavailable` (see [bookings.md](bookings.md)).

```json
{
  "date": "2026-12-05",
  "timeZone": "Asia/Amman",
  "serviceAreaId": "…",
  "durationMinutes": 45,
  "totalPrice": 7.5,
  "slots": [
    { "startsAt": "2026-12-05T10:00:00+03:00", "endsAt": "2026-12-05T10:45:00+03:00" },
    { "startsAt": "2026-12-05T11:00:00+03:00", "endsAt": "2026-12-05T11:45:00+03:00" }
  ]
}
```

`durationMinutes` and `totalPrice` cover the package plus the selected extras for that vehicle category.
An empty `slots` list means the day is fully booked, closed, or has no staff on shift.

| Error | Status | When |
|---|---|---|
| `scheduling.location_invalid` | 400 | Latitude/longitude out of range |
| `scheduling.location_not_covered` | 400 | Outside every active service area |
| `catalog.package_unavailable` / `catalog.extra_unavailable` | 400 | Inactive, or not priced for this vehicle category |
| `scheduling.date_out_of_range` | 400 | Before today or beyond the booking horizon |

### How slots are calculated

- **Start times.** Appointments start at opening time + n × slot interval (default every 60 minutes, 10:00–20:00).
  The job must finish by closing time.
- **Lead time.** Slots must start at least the minimum lead time from now (default 60 minutes).
- **Horizon.** Bookings can be made from today up to the horizon (default 14 days ahead).
- **Closures.** Closure days (holidays) have no slots.
- **Staffing.** A slot is offered if at least one active employee meets all of these conditions:
  - The employee has a shift that covers the whole job, and no unavailability during it.
  - The job does not overlap the employee's other jobs.
  - The employee can reach the job from the previous job in the same shift, and reach the next one after it.

  "Can reach" means two things. The gap between jobs must be at least the travel estimate plus the buffer.
  The travel estimate itself must be at most the maximum travel time.
- **Travel estimate.** Straight-line distance × road factor ÷ average speed. The defaults are 1.4 and 25 km/h,
  with a minimum of 5 minutes. The buffer is 10 minutes and the maximum travel time is 45 minutes.
- **Assignment.** When several employees qualify, the job goes to the one with the fewest booked minutes that
  day. Reservations are serialized in the database, so two customers can never get the same employee for
  overlapping times.

## Employee app

Employees sign in with WhatsApp OTP using `"app": "Employee"`. Their account is created when an admin
creates the employee.

| Endpoint | Notes |
|---|---|
| `GET /employee/me` | Own profile |
| `GET /employee/shifts?from=&to=` | Own shifts; defaults to now through the next 14 days |

## Admin: employees

| Endpoint | Notes |
|---|---|
| `GET /admin/employees` | |
| `GET /admin/employees/{id}` | |
| `POST /admin/employees` | `{ mobile, employeeCode, fullName }` → 201. `409 identity.mobile_in_use`, `409 employees.code_duplicate` |
| `PUT /admin/employees/{id}` | `{ employeeCode, fullName, isActive }` → `{ employee, affectedReservations, reassigned, needsAttention }` |

The employee code is up to 20 letters, digits or dashes, and is stored upper-case. Setting `isActive: false`
blocks sign-in and new assignments.

Roster changes (editing or cancelling a shift, adding unavailability, deactivating) re-plan the employee's
upcoming bookings in the same transaction:

- `affectedReservations`: bookings that no longer fit this employee.
- `reassigned`: of those, how many were moved automatically to another employee at the same time.
- `needsAttention`: how many nobody else could take. They keep their time, lose their employee and are flagged
  for an admin (`GET /admin/bookings?needsAttention=true`; see [bookings.md](bookings.md)).

### Shifts

Shifts are individual entries; there are no recurring templates. A shift lasts at most 16 hours and must not
overlap the same employee's other shifts. Adjacent shifts are allowed.

| Endpoint | Notes |
|---|---|
| `GET /admin/employees/{id}/shifts?from=&to=` | |
| `POST /admin/employees/{id}/shifts` | `{ startsAt, endsAt, notes? }` → 201. `400 employees.shift_invalid`, `409 employees.shift_overlap`, `400 employees.inactive` |
| `PUT /admin/employees/{id}/shifts/{shiftId}` | Same body → `{ shift, affectedReservations, reassigned, needsAttention }` |
| `DELETE /admin/employees/{id}/shifts/{shiftId}` | Cancels → `{ shift, affectedReservations, reassigned, needsAttention }` |

### Unavailability

Use this for sick leave, a vehicle breakdown and similar. The employee is excluded from new assignments
immediately.

| Endpoint | Notes |
|---|---|
| `GET /admin/employees/{id}/unavailability` | |
| `POST /admin/employees/{id}/unavailability` | `{ startsAt, endsAt, reason }` → 201 `{ unavailability, affectedReservations, reassigned, needsAttention }`. Max 90 days |
| `DELETE /admin/employees/{id}/unavailability/{unavailabilityId}` | 204 |

## Admin: scheduling settings

The same settings apply to every service area.

`GET /admin/scheduling/settings` and `PUT /admin/scheduling/settings` use this body:

```json
{
  "weeklyHours": [{ "day": "Sunday", "isOpen": true, "opensAt": "10:00", "closesAt": "20:00" }],
  "slotIntervalMinutes": 60,
  "minimumLeadTimeMinutes": 60,
  "bookingHorizonDays": 14,
  "bufferMinutes": 10,
  "averageSpeedKmh": 25,
  "roadDistanceFactor": 1.4,
  "minimumTravelMinutes": 5,
  "maximumTravelMinutes": 45,
  "customerChangeCutoffMinutes": 120
}
```

`customerChangeCutoffMinutes` (0–2880) is how long before the start a customer can still cancel or
reschedule in the app. Admins are not bound by it.

`weeklyHours` must contain all 7 days, and each open day must close after it opens. Invalid input returns
`400 scheduling.settings_invalid`.

| Endpoint | Notes |
|---|---|
| `GET /admin/scheduling/closures` | |
| `POST /admin/scheduling/closures` | `{ startDate, endDate, reason }` (inclusive local dates) → 201. `400 scheduling.closure_invalid` |
| `DELETE /admin/scheduling/closures/{id}` | 204. `404 scheduling.closure_not_found` |
