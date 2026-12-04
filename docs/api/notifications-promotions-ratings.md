# Notifications, coupons, ratings and Contact Us (Phase 6)

Base path `/api/v1`. Conventions (errors, `Accept-Language`, auth) are in [identity.md](identity.md). Booking
quotes and the coupon on checkout are in [bookings.md](bookings.md).

## Notifications

Booking and visit events create a notification for the customer, and job changes create one for the employee.
Each notification is shown **in the app** (inbox below). It is also sent by **push**, **WhatsApp** and **SMS**
when the event's template turns those channels on and the server has a provider configured.

| Event | To | Sent when |
|---|---|---|
| `booking.confirmed` | customer | A booking is created (app or admin) |
| `booking.rescheduled` | customer | The time changes |
| `booking.cancelled` | customer | Cancelled by the customer or an admin |
| `booking.reminder` | customer | Before the start, at the configured reminder times |
| `visit.on_the_way` / `visit.arrived` / `visit.started` / `visit.completed` | customer | The employee's visit steps. `visit.completed` invites the customer to rate |
| `visit.customer_unavailable` | customer | The employee could not reach the customer |
| `payment.received` | customer | Cash was recorded (includes the receipt number) |
| `job.assigned` | employee | A job is assigned to them (new booking, reassignment, roster change) |
| `job.removed` | employee | A job is taken from them or cancelled |
| `job.rescheduled` | employee | Their job's time changes and they keep it |

Notifications are written in the same database transaction as the change that caused them. A background worker
then delivers them, so a failed WhatsApp or push call never fails or slows the booking request.

- Failed deliveries are retried after 1, 5, 15 and 60 minutes; after 5 attempts they are `Failed`.
- Deliveries still undelivered 6 hours after the event are `Skipped` ("expired"). An old reminder is worse than none.
- Push to a user with no registered device is `Skipped` with `no_device`. Tokens the provider rejects are removed.
- Texts are rendered from the current template when the worker sends them. Customers get their preferred
  language and employees get Arabic.

### Inbox (customer and employee apps)

| Endpoint | Notes |
|---|---|
| `GET /me/notifications?page=1&pageSize=20` | Newest first. `{ items, total, unread, page, pageSize }` |
| `POST /me/notifications/{id}/read` | `204`. `404 communications.notification_not_found` if it is not this user's |
| `POST /me/notifications/read-all` | `204` |
| `PUT /me/devices` | `{ "token": "<FCM/APNs token>", "platform": "ios" \| "android" }` → `204`. Call after sign-in and whenever the token changes |
| `DELETE /me/devices?token=…` | `204`. Call on sign-out |

```json
{
  "id": "…",
  "event": "booking.confirmed",
  "title": "Booking confirmed",
  "body": "Your car wash K7M2Q9XA is booked for Fri 5 Dec at 10:00 AM.",
  "bookingId": "…",
  "createdAt": "…",
  "readAt": null
}
```

`title` and `body` follow `Accept-Language`. `bookingId` lets the app open the booking or job. A `job.removed`
booking is no longer visible to that employee. An invalid device body returns `400 communications.device_invalid`.

### Admin: templates, reminders, delivery log

| Endpoint | Notes |
|---|---|
| `GET /admin/notification-templates` | Every event with its current texts, channels, allowed `placeholders`, defaults and `isCustomized` |
| `PUT /admin/notification-templates/{event}` | `{ title: {en, ar}, body: {en, ar}, inApp, push, whatsApp, sms }`. Title ≤ 100, body ≤ 500 characters |
| `DELETE /admin/notification-templates/{event}` | Back to the built-in text |
| `GET /admin/notification-settings` | `{ firstReminderMinutes, secondReminderMinutes, channels: { push, whatsApp, sms } }`. `channels` says which providers are configured |
| `PUT /admin/notification-settings` | `{ firstReminderMinutes, secondReminderMinutes }`, each 0 (off) to 10080 |
| `GET /admin/notifications/deliveries?status=&channel=&userId=&page=&pageSize=` | Push / WhatsApp / SMS attempts, newest first, with masked recipient, attempts and last error |

Templates use placeholders in braces, for example `{reference}`, `{date}`, `{time}`, `{plate}`, `{employee}`,
`{amount}`, `{currency}` and `{receipt}`. Each event allows only the placeholders listed for it. Unknown ones
return `400 communications.template_invalid`, and unknown events return `404 communications.event_not_found`.
WhatsApp normally needs pre-approved message templates. When the real WhatsApp provider is connected, its
approved template names will be mapped per event in the adapter.

Reminders default to 24 hours and 2 hours before the start. Each reminder is sent once per booking and start
time. A rescheduled booking gets fresh reminders. A booking made after a reminder's time skips that reminder.
If both are due at once (for example, booked 3 hours ahead with a 2-hour reminder), only the nearest is sent.

### Providers (server configuration)

| Setting | Values |
|---|---|
| `Notifications:Push:Provider` | `None` (default) or `Fake` (logs only; refused in Production). An FCM adapter needs Firebase credentials |
| `Notifications:WhatsApp:Provider` | `None` or `Fake`. A WhatsApp Business adapter is pending credentials and approved templates |
| `Notifications:Sms:Provider` | `None` or `Fake`. An SMS gateway adapter is pending a provider choice |
| `Notifications:Dispatcher:Enabled` / `IntervalSeconds` | Background delivery on (default) and how often it runs (default 5 s) |
| `Notifications:Reminders:Enabled` | Reminder job on (default; it runs every minute) |

Development uses `Fake` push and WhatsApp, so deliveries appear as `Sent` in the log without leaving the machine.

## Coupons

A coupon is a code giving a percentage discount (optionally capped) or a fixed amount in JOD. It applies to a
whole checkout. With several vehicles, the discount is split across their bookings in proportion to their
prices, rounded to fils. The last booking takes the remainder, so the shares add up exactly.

Customer: `POST /bookings/quote` shows the price before booking. `POST /bookings` takes `couponCode`; see
[bookings.md](bookings.md). Errors from either:

| Error | Status | When |
|---|---|---|
| `promotions.coupon_invalid` | 400 | Unknown or inactive code |
| `promotions.coupon_expired` | 400 | Before `validFrom` or after `validTo` |
| `promotions.coupon_min_amount` | 400 | Order below `minSubtotal` (the title names the amount) |
| `promotions.coupon_first_booking_only` | 400 | The customer already has a booking that was not cancelled |
| `promotions.coupon_used_up` | 409 | `maxRedemptions` reached |
| `promotions.coupon_already_used` | 409 | `maxPerCustomer` reached for this customer |

A coupon error books nothing. A use is counted when the bookings are created. If **every** booking of that
checkout is cancelled, the use is given back. Cancelling only some of them keeps it.

### Admin

| Endpoint | Notes |
|---|---|
| `GET /admin/coupons?search=` | All coupons with `redemptions` (active uses) |
| `POST /admin/coupons` | `{ "code": "SUMMER-25", "coupon": { … } }` → `201` |
| `PUT /admin/coupons/{id}` | `{ … }` (the code cannot change; deactivate and create a new one instead) |

```json
{
  "description": { "en": "10% off", "ar": "خصم 10%" },
  "discountType": "Percentage",
  "value": 10,
  "maxDiscount": 5,
  "minSubtotal": null,
  "validFrom": "2026-12-01T00:00:00+03:00",
  "validTo": "2027-01-01T00:00:00+03:00",
  "maxRedemptions": 500,
  "maxPerCustomer": 1,
  "firstBookingOnly": false,
  "isActive": true
}
```

- Codes are 3–20 characters (A–Z, 0–9, `-`) and are stored upper-case. Customers may type them in any case.
- `value` is 0–100 for `Percentage`, and a positive JOD amount with up to 3 decimals for `FixedAmount`.
- `validTo` must be after `validFrom`.
- Errors: `promotions.code_invalid` / `promotions.values_invalid` (400), `promotions.code_taken` (409),
  `promotions.not_found` (404), `promotions.concurrent_change` (409).

The receipt shows the discount as its own line, for example `Discount (SUMMER-25)` with a negative price. The
employee collects the discounted total.

## Ratings

After a booking is `Completed`, the customer may rate it once, within 30 days.

| Endpoint | Notes |
|---|---|
| `POST /me/bookings/{id}/rating` | `{ "score": 1-5, "comment": "optional, ≤ 500" }` → `201 { score, comment, createdAt }` |
| `GET /me/bookings/{id}/rating` | `404 bookings.rating_not_found` if not rated yet |
| `GET /admin/ratings?from=&to=&employeeId=&maxScore=&page=&pageSize=` | Ratings newest first, plus `summary: { count, average, distribution }` (counts of 1–5 stars) |

`from` and `to` are dates (`YYYY-MM-DD`, the day the rating was given, in Amman). `maxScore` filters the list, for example `2` for
low ratings to follow up. The summary still covers all scores for the other filters. The admin booking detail
includes `rating`.

Errors: `bookings.rating_invalid` (400), `bookings.rating_not_allowed` (409: not completed, or more than 30 days
ago), `bookings.already_rated` (409), `bookings.not_found` (404: not this customer's booking).

## Contact Us

`GET /contact` (no sign-in) returns what the customer app shows, with texts in the request language:

```json
{
  "whatsApp": "+962791234567",
  "phone": "+96265000000",
  "email": "help@example.com",
  "website": "https://example.com",
  "address": "Abdoun, Amman",
  "workingHours": "Daily 10 AM–8 PM",
  "message": null
}
```

Admins edit it with `GET` / `PUT /admin/contact`. The PUT body holds the same fields, with `address`,
`workingHours` and `message` as `{ en, ar }`. Empty fields are hidden in the app. Phone numbers must be
international (`+` and 8–15 digits; spaces are removed), the email must be valid, and the website must use
`https`. Otherwise the response is `400 communications.contact_invalid`.
