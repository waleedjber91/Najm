# MVP acceptance checklist

Use this before a release. Each line names the automated test that covers it (backend integration tests are in
`backend/tests/Najm.IntegrationTests`). The manual steps run against a local stack (see the README).

## Automated

- **End-to-end MVP** (`Administration/AdminOperationsTests.Mvp_end_to_end_…`). It walks this flow:
  1. A customer books.
  2. Another customer cancels.
  3. The employee goes on the way, arrives (GPS checked), starts and completes the visit.
  4. Cash is recorded and the customer rates the visit.
  5. The admin records attendance.
  6. The operations report and the bookings, cash and attendance CSV exports show the right figures.
- **Sign-in:** OTP, refresh rotation, reuse detection and rate limits (`Identity/*`).
- **Catalog, coverage, vehicles and addresses** (`Catalog`, `Coverage`, `Customers`).
- **Booking rules:** availability, double-booking, cut-offs, reschedule and cancel (`Bookings/BookingTests`).
- **Visit steps, photos, arrival radius, cash and voids** (`Execution/ServiceExecutionTests`).
- **Notifications, reminders, coupons, ratings and Contact Us** (`Engagement/EngagementTests`).
- **Attendance rules, the audit log, branding and customer deactivation** (`Administration/AdminOperationsTests`).
- **Admin site:** `npm run lint && npm run build` (apps/admin).
- **Apps:** `flutter analyze && flutter test` (apps/employee_flutter, apps/customer_flutter).

## Manual (on a simulator or device, both languages)

- [ ] **Customer app.**
  - Sign up, give a name, add a car and an address on the map.
  - Book, apply a coupon, see it under Bookings.
  - Reschedule, then cancel, inside the allowed time.
- [ ] **Employee app.**
  - See today's jobs.
  - Go on the way, arrive at the address, take before and after photos, complete the visit, record cash.
- [ ] **Customer app, after the visit.** Live progress updates; receipt shown; rate the visit.
- [ ] **Admin.** Dashboard counts and the "Needs attention" list match the bookings page.
- [ ] **Admin.** A booking's details show the timeline, photos, cash and rating.
- [ ] **Admin attendance.**
  - Record today's shifts.
  - Adjust one with a reason.
  - The change appears in the audit log with that reason.
- [ ] **Admin reports.** Totals for last week look right; each CSV opens in Excel with Arabic text readable.
- [ ] **Admin branding.**
  - Change the name and colour; the admin site changes at once.
  - Both apps show the change after a restart.
  - Restore the original values.
- [ ] **Admin customers.**
  - Deactivate a test customer with a reason; they cannot sign in.
  - Activate them again.
- [ ] **Admin employees.** "Copy week" repeats a week's shifts, and existing ones are skipped.
- [ ] **Arabic.** Screens are right-to-left, and dates, numbers and money read correctly.
- [ ] **Accessibility.** Screen reader (VoiceOver / TalkBack): icon buttons announce their purpose.
- [ ] **Errors.**
  - An unknown admin URL shows the 404 page.
  - With the API stopped, the screens show an error with Retry, not a blank page.

## Before production

- [ ] **Secrets set**, never committed:
  - `Identity:Jwt:SigningKey`, `Identity:Otp:HashKey` and `Storage:UrlSigningKey`;
  - HiVouch credentials via user secrets or the host's secret store.
- [ ] **Real providers configured** for OTP, WhatsApp and push. The `Fake` providers are refused in Production.
- [ ] **Branding.** The final name, colour and logo are saved.
- [ ] **Business setup.**
  - Service areas, vehicle categories and packages with prices.
  - Employees and shifts.
  - Scheduling settings and Contact Us.
- [ ] **Database.** Backups and a persistent volume for uploaded photos.
