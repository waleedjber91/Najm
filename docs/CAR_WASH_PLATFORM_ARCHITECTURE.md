# Najm / نجم --- MVP Architecture & Implementation Blueprint

**Purpose:** A practical, Copilot-ready blueprint for building the first
operational release of Najm, a scheduled mobile car-wash service in
Jordan.

**Product principle:** Build the smallest reliable system that can
operate the business, validate demand, and support day-to-day bookings.
Keep the code structured for growth, but do not build enterprise
infrastructure or speculative features.

**Status:** Requirements baseline --- 3 December 2026\
**Initial market:** Selected service areas in Amman, Jordan\
**Currency / time zone:** JOD / `Asia/Amman`

------------------------------------------------------------------------

## 1. Product scope and operating model

Najm provides scheduled mobile car-wash services. Customers book a
service for a specific vehicle, location, date, and fixed appointment
start time. Company-employed washers travel to the customer and perform
the service.

-   Washers are employees, not independent marketplace providers.
-   One employee handles one vehicle per booking.
-   A customer may book multiple vehicles in one booking flow. Create a
    separate booking record for each vehicle so assignment, service
    progress, and cash collection remain independently trackable.
-   Bookings are scheduled only; no on-demand dispatch.
-   Employees cannot accept or reject assignments.
-   The system confirms bookings automatically only when a valid slot
    and employee capacity are available.
-   Admins can manage service areas and operations from a responsive web
    dashboard.
-   Najm is a temporary product name. Branding must be configurable.

### MVP success criteria

1.  A customer can register, browse services, save vehicles and
    addresses, see genuinely available slots, and create a booking.
2.  The system prevents overbooking and assigns one available employee
    to each vehicle booking.
3.  An employee can navigate to a job, update service status, capture
    required evidence photos, collect cash, and complete the job.
4.  Customers receive booking/status notifications, a cash payment
    receipt, and can rate completed services.
5.  Admins can manage the service catalog, areas, staff, shifts,
    bookings, attendance, cash-payment records, and basic operational
    settings.
6.  The platform can be developed locally on a Mac and deployed later
    without redesigning the application.

------------------------------------------------------------------------

## 2. Confirmed MVP decisions

  -----------------------------------------------------------------------
  Area                                MVP decision
  ----------------------------------- -----------------------------------
  Customer app                        Flutter, iOS and Android

  Employee app                        Separate Flutter app, iOS and
                                      Android

  Admin                               Responsive React web dashboard

  Backend                             ASP.NET Core Web API, C#/.NET

  Architecture                        Modular monolith; no microservices

  Database                            PostgreSQL

  API documentation                   Swagger / OpenAPI

  Maps                                Google Maps behind a small provider
                                      interface

  Launch geography                    Selected areas in Amman; admins can
                                      activate/deactivate areas

  Area configuration                  Same packages, prices, hours, and
                                      booking rules across all active
                                      areas

  Service catalog                     Exterior/interior washing, steam
                                      cleaning, polishing, detailing

  Promotions                          Simple coupons and promotional
                                      discounts only

  Payments                            Cash on service delivery only

  Online payment / wallet             Deferred; no gateway, wallet,
                                      top-up, or refund workflow in MVP

  Cash collection                     Washer collects cash and can mark
                                      booking paid before or after
                                      service completion

  Receipt                             In-app digital cash receipt after
                                      payment is recorded

  Customer feedback                   Rating after completion; complaints
                                      go to Contact Us page

  Cancellation / rescheduling         Customer self-service up to 2 hours
                                      before appointment; otherwise
                                      direct to Contact Us

  Booking edits                       Confirmed booking package, extras,
                                      and location cannot be edited;
                                      cancel/rebook subject to policy

  Customer account                    Mandatory registration/login;
                                      guests may browse only

  Customer authentication             Jordanian mobile number + WhatsApp
                                      OTP; intended provider Hivouch;
                                      credentials/configuration supplied
                                      later

  Booking confirmation                Automatic, after server-side
                                      availability validation and
                                      employee assignment

  Booking horizon                     Same day through 14 days ahead

  Minimum lead time                   At least 1 hour from current time

  Appointment time                    Fixed start times, e.g. 10:00,
                                      11:00, 12:00

  Initial operating hours             Daily 10:00 AM--8:00 PM,
                                      configurable by admin

  Time zone                           `Asia/Amman`

  Customer location                   GPS, manual map pin, or saved
                                      address

  Customer vehicles                   Multiple vehicles; one default
                                      vehicle; admin-managed
                                      make/model/color lists

  Vehicle photos                      Not required

  Employee assignment                 Basic automatic assignment; admin
                                      can manually assign/reassign

  Employee shifts                     Individually created/managed by
                                      admins; no recurring shift
                                      templates in MVP

  Employee availability               Admin can mark unavailable for a
                                      period; affected bookings must be
                                      reassigned or flagged

  Employee attendance                 Managed by admin/HR in dashboard;
                                      no employee clock-in/out

  Employee GPS                        During assigned working hours; used
                                      for operational visibility and
                                      job-location checks

  Employee service photos             Mandatory before/after photos
                                      captured using in-app camera

  Customer complaints                 No in-app ticketing; redirect to
                                      Contact Us

  Loyalty/referrals                   Deferred

  Advanced analytics/route            Deferred
  optimization                        
  -----------------------------------------------------------------------

------------------------------------------------------------------------

## 3. Applications and responsibilities

### 3.1 Customer mobile app

MVP screens and capabilities:

-   Welcome, language selection, registration/login, WhatsApp OTP
    verification.
-   Browse service categories, packages, descriptions, features,
    durations, and prices.
-   View optional extras and vehicle-specific price/duration
    adjustments.
-   Manage profile, multiple vehicles, and saved addresses.
-   Select a service area/location, vehicle, package, extras, date, and
    fixed time slot.
-   View only slots returned as available by the backend.
-   Review booking summary and submit.
-   View booking confirmation, reference, status, and booking history.
-   Cancel or reschedule up to two hours before the appointment.
-   View booking details and service status.
-   Receive push/in-app notifications and WhatsApp/SMS messages where
    configured.
-   View cash payment receipt after the washer records payment.
-   Rate completed service (1--5 stars).
-   Contact Us page with configurable support channels.
-   View and update preferred app language.

Customers may browse without an account, but authentication is mandatory
before booking.

### 3.2 Employee mobile app

-   Login using an admin-created employee account.
-   View own shifts and daily assigned bookings.
-   View assigned job details and customer location.
-   Open navigation using the device's map application.
-   Update job status:
    1.  On the Way
    2.  Arrived
    3.  Service Started
    4.  Completed
-   Capture mandatory before-service and after-service photos using the
    in-app camera only.
-   Submit cash payment status and amount collected; this can happen
    before or after service completion.
-   View own relevant booking history and basic personal performance
    summary.
-   View own upcoming shifts.

Employees cannot: - Sign up publicly. - Accept/reject assignments. - See
other employees' bookings. - See customer wallet/payment details beyond
the amount due and their assigned booking's collection state. - Edit
package, price, or customer booking details.

Customer phone/contact details should be visible to the assigned
employee only when operationally needed (recommended: from two hours
before the appointment until the job is completed/cancelled). Do not
expose unrelated customer history.

### 3.3 Admin dashboard

Keep the dashboard focused on daily operations:

-   Dashboard with today's bookings and simple operational counts.
-   Manage service areas (create, activate, deactivate, define
    coverage).
-   Manage service packages, descriptions, images, durations, prices,
    and extras.
-   Manage vehicle categories, makes, models, and colors.
-   Manage coupons and promotional discounts.
-   Manage customers and employee accounts.
-   Manage employee shifts, availability, and attendance.
-   View bookings; create a booking on behalf of a customer.
-   Manually assign/reassign employees when needed.
-   Resolve assignment failures and unavailable-employee conflicts.
-   View booking status and cash-payment records.
-   Record/adjust attendance with an audit reason.
-   View service ratings.
-   Configure operating hours, slot rules, cancellation cutoff, grace
    period, GPS radius, and support contact details.
-   Configure app branding, languages, and notification
    templates/settings.
-   View basic booking and cash collection summaries.

Do not build a complex CRM, ticketing platform, payroll system,
fleet-management module, route-optimization suite, or enterprise BI
dashboard.

------------------------------------------------------------------------

## 4. Lean technical architecture

### 4.1 High-level design

Use a single deployable ASP.NET Core application with clear internal
modules. The mobile apps and React dashboard consume its REST API.

``` text
Customer Flutter App ─┐
Employee Flutter App ─┼── HTTPS / REST ── ASP.NET Core Modular Monolith ── PostgreSQL
React Admin Dashboard ┘                         │
                                                ├── WhatsApp OTP provider (Hivouch adapter)
                                                ├── Push notifications (FCM / APNs)
                                                ├── SMS provider (optional/configurable)
                                                ├── Google Maps API (provider adapter)
                                                └── Image/object storage (photo evidence)
```

Start without Redis, SignalR, message brokers, Kubernetes, or
microservices. Add infrastructure only when measured operational needs
justify it. For MVP, use ordinary HTTP APIs and a lightweight
background-job mechanism only for scheduled reminders/cleanup if
required. A hosted background service plus PostgreSQL-backed job records
is sufficient initially.

### 4.2 Backend modules

Keep modules separated in code, but deploy together:

1.  **Identity** --- customer/employee/admin authentication, OTP
    verification, sessions, roles.
2.  **Customers** --- customer profiles, saved addresses, vehicles.
3.  **Catalog** --- service categories, packages, extras, vehicle
    categories, makes/models/colors.
4.  **Coverage** --- service areas and address coverage validation.
5.  **Scheduling** --- operating hours, shifts, slot calculation,
    capacity, travel/buffer rules.
6.  **Bookings** --- booking creation, lifecycle, cancellation,
    rescheduling, assignment.
7.  **Employees** --- employee profiles, shifts, availability,
    attendance.
8.  **Payments** --- cash collection records and receipts only in MVP.
9.  **Promotions** --- coupons and simple discounts.
10. **Notifications** --- templates, dispatch adapters, delivery logs.
11. **Feedback** --- service ratings.
12. **Administration/Audit** --- settings, permissions, audit events.

Do not force every module into a separate deployable service. Use module
boundaries, interfaces, and dependency direction within one solution.

### 4.3 Suggested repository structure

``` text
najm/
  backend/
    Najm.sln
    src/
      Najm.Api/
      Modules/
        Identity/
        Customers/
        Catalog/
        Coverage/
        Scheduling/
        Bookings/
        Employees/
        Payments/
        Promotions/
        Notifications/
        Feedback/
        Administration/
      BuildingBlocks/
        Domain/
        Application/
        Infrastructure/
    tests/
      Najm.UnitTests/
      Najm.IntegrationTests/
  apps/
    customer_flutter/
    employee_flutter/
    admin_web/
  docs/
    CAR_WASH_PLATFORM_ARCHITECTURE.md
    api/
  infra/
    local/
      docker-compose.yml
```

The exact project split can be adjusted by the developer, but preserve
clear module ownership and avoid one giant project with all business
logic in controllers.

------------------------------------------------------------------------

## 5. Core business rules

### 5.1 Service catalog and pricing

-   Admins create, edit, activate, and deactivate service packages.
-   All planned service types are available at launch: exterior washing,
    interior washing, steam cleaning, polishing, detailing.
-   Packages can contain configurable features and optional extras.
-   Package and extra descriptions should support Arabic and English.
-   Prices and durations can vary by vehicle category.
-   Vehicle categories are configurable (e.g. sedan, hatchback, SUV,
    large SUV, pickup, van, luxury/sports vehicle, motorcycle if
    offered).
-   Each package/extra stores its estimated service duration.
-   Use JOD only.
-   Simple coupons support fixed-amount or percentage discounts,
    validity dates, usage limits, and basic eligibility conditions.
-   Save a price/duration snapshot on each booking so later catalog
    changes do not rewrite historical bookings.
-   Initially all active areas share one catalog, price list, operating
    schedule, and booking policy.

Tax handling: keep the MVP configurable and do not hardcode tax
assumptions. If tax calculation is required for launch, admins can
configure the rate and whether listed prices are tax-inclusive; store
the applied tax snapshot on the booking/receipt. Confirm applicable
Jordanian invoicing/tax obligations with the business's accountant
before production.

### 5.2 Vehicle records

A customer can register multiple vehicles. Fields:

-   Vehicle category
-   Make
-   Model
-   Manufacture year
-   Color
-   Plate number

Make/model/color options are managed in the admin dashboard. Model
choices are filtered by make. Plate number is mandatory; support
flexible Jordanian plate entry rather than brittle hard-coded
validation. Normalize whitespace and Arabic/English numerals for
search/display where appropriate.

-   One vehicle may be designated as the customer's default.
-   A vehicle attached to an active booking cannot be edited until that
    booking is no longer active.
-   Vehicles should not be hard-deleted if they are referenced by
    bookings; retain historical booking snapshots.

### 5.3 Customer addresses and coverage

Allow a customer to: - Use current GPS location. - Place a pin manually
on the map. - Save multiple named addresses (Home, Work, etc.).

Address fields should include label, latitude/longitude, building
number, floor, apartment, optional access instructions, gate code,
parking details, and landmark.

Before displaying bookable slots, validate that the location falls
within an active service area. Use a simple polygon or manageable area
boundary representation. Do not implement complex geographic
optimization.

### 5.4 Booking creation and capacity

The backend is the source of truth for availability. Never trust a slot
calculated only on the mobile client.

A booking contains exactly one vehicle, one package, optional extras,
one service location, one appointment start time, and one assigned
employee. A multi-vehicle customer flow creates multiple linked booking
records.

Rules: - Same-day bookings are allowed. - The earliest slot must be at
least one hour after the current Amman local time at the time of
booking. - Customers can book up to 14 days ahead. - Use fixed
appointment start times. - Initial operating hours are daily
10:00--20:00, configurable by admin. - Admin can manage operating
days/hours, exceptional closures, holidays, and seasonal schedules. -
Slot availability must consider service duration, employee shift,
existing assignments, travel time, and a configurable buffer. - No
employee can be assigned to overlapping jobs. - A slot is displayed only
if the system can reserve capacity for it. - Revalidate capacity
transactionally when the customer submits. If capacity changed in the
meantime, return a clear unavailable-slot response and ask the customer
to choose another slot. - Use database constraints/transactional locking
or an equivalent concurrency-safe strategy to prevent double booking. -
Booking is confirmed automatically only after an employee is
successfully assigned. - Admin can manually assign/reassign when
necessary.

For a multi-vehicle booking flow, reserve each vehicle booking safely.
If the requested set cannot be fully reserved, clearly explain which
bookings succeeded or fail; preferably make the group operation atomic
so customers are not left with an unexpected partial order.

### 5.5 Automatic employee assignment

Implement a simple, deterministic assignment strategy: 1. Find active
employees with a shift covering the requested service interval. 2.
Exclude employees marked unavailable. 3. Exclude employees with
overlapping bookings, including travel and buffer time. 4. Check the
employee can reach the location within the configured travel allowance.
Start with a simple distance/time estimate; do not optimize multi-stop
routes. 5. Select the eligible employee with the lowest assigned
workload for the relevant period; use a stable tie-breaker. 6. Save the
assignment within the same transaction as booking confirmation.

If no employee is eligible, do not confirm the booking. Return no
availability or flag the issue for admin if it occurs during an
administrative operation.

If an employee becomes unavailable after assignments exist, attempt to
reassign affected future bookings. If no replacement exists, flag them
clearly for admin resolution. Record the reason and assignment history.

### 5.6 Booking lifecycle

Suggested statuses:

-   `PendingConfirmation` --- transient internal state while the
    transaction validates/reserves capacity.
-   `Confirmed`
-   `OnTheWay`
-   `Arrived`
-   `ServiceStarted`
-   `Completed`
-   `Cancelled`
-   `CustomerUnavailable` --- optional operational exception if
    implemented in the first release.

Keep payment status separate: - `Unpaid` - `Paid`

The employee can mark cash as paid at any point during the visit, before
or after service completion. Do not infer service completion from
payment or payment from service completion.

Record all status transitions with actor, timestamp, and optional
reason. Customer can cancel/reschedule through the app only when more
than two hours remain before the appointment. Inside the two-hour
cutoff, show Contact Us information and do not offer self-service
actions. Rescheduling must atomically release old capacity and reserve
the new slot.

Confirmed booking details (vehicle, package, extras, and location)
cannot be edited by the customer. The customer must cancel and create a
new booking, subject to the cutoff.

### 5.7 Employee service workflow and evidence

-   Employee selects an assigned job and marks On the Way.
-   On arrival, app checks GPS proximity to the booking pin using a
    configurable default radius (e.g. 100 metres) and records GPS
    accuracy/time.
-   Employee captures mandatory before-service photos using the in-app
    camera only.
-   Employee starts service.
-   Employee captures mandatory after-service photos using the in-app
    camera only.
-   Employee marks service completed.
-   Employee can record cash collection independently at any point
    during the visit.

For photo evidence, store booking, employee, photo type, captured
timestamp, latitude/longitude, GPS accuracy, and storage reference. Do
not allow gallery uploads for employee evidence. If GPS validation fails
due to accuracy or signal, show a clear retry path and allow only an
authorized admin override with a recorded reason.

Customer-uploaded booking photos are optional and may use the gallery,
with configurable limits and standard image validation. Keep access
restricted to the customer, assigned employee, and authorized admins.

GPS tracking should be limited to assigned working hours/operational
need. Clearly request and explain location permissions. Avoid collecting
background location outside work periods.

### 5.8 Cash payments and receipts

MVP is cash-only: - Customer pays the washer directly at the service
location. - Employee can mark the booking paid before or after service
completion. - Store amount, method (`Cash`), booking, employee,
timestamp, and status. - A payment record should be immutable once
confirmed; corrections should use an auditable adjustment/void process
available to authorized admins. - On successful recording, customer
receives an in-app digital cash receipt showing booking reference,
amount, method, and payment date/time. - Admin dashboard shows cash
collection records and simple totals by employee/date/status.

Explicitly out of scope for MVP: - HyperPay or other online gateway. -
Apple Pay / Google Pay. - Customer wallet or top-ups. - Refunds. - Card
data storage.

Design the Payments module so online providers can be added later
without changing booking domain logic.

### 5.9 Notifications

Use provider adapters and configurable templates. Initial event set:

-   WhatsApp OTP via Hivouch (provider configuration supplied later).
-   Booking confirmed.
-   Booking reminder (recommended 24 hours and 2 hours before).
-   Booking cancelled/rescheduled.
-   Employee On the Way / Arrived.
-   Service started / completed.
-   Cash payment recorded and receipt available.

Use push notifications via FCM/APNs and in-app notifications.
WhatsApp/SMS delivery depends on provider configuration, approved
templates, consent, and local requirements. Store delivery attempts and
provider references; do not make booking success depend on a
non-critical notification provider being available.

Support Arabic and English templates and user language preference. Keep
promotional notifications simple and ensure required consent/opt-out
handling is respected.

### 5.10 Ratings and Contact Us

-   After service completion, customer can submit a 1--5 star rating.
-   One rating per booking; optional short text may be included if
    desired.
-   Admin can view ratings.
-   Do not build in-app complaint submission or ticketing in MVP.
    Complaints should direct users to a configurable Contact Us page
    with WhatsApp, phone, email, or other configured channels.

------------------------------------------------------------------------

## 6. Scheduling and availability design

### 6.1 Inputs to slot calculation

-   Active service area and coverage validation.
-   Business operating hours and exceptional closures.
-   Employee shifts and availability.
-   Existing employee assignments.
-   Package and add-on duration for the selected vehicle category.
-   Travel allowance and configurable buffer.
-   One-hour minimum lead time.
-   Fourteen-day maximum booking horizon.
-   Appointment fixed-start-time interval/configuration.

### 6.2 Slot calculation approach

Do not generate slots in Flutter. The client requests availability from
the API with location, vehicle category, package, extras, and date. The
backend:

1.  Validates the location is in an active service area.
2.  Calculates total service duration from the current catalog.
3.  Loads business hours and employee shifts for the date.
4.  Excludes unavailable employees and occupied intervals.
5.  Applies travel/buffer allowance.
6.  Generates configured fixed start times that satisfy all rules.
7.  Returns only bookable slots, with an opaque availability token or
    sufficient server-side context if needed.

At submission, recalculate/revalidate inside a database transaction.
Availability results are advisory until booking confirmation succeeds.

### 6.3 Keep scheduling deliberately simple

MVP does not need: - Multi-stop route optimization. - Predictive
demand. - Dynamic pricing. - Complex dispatch scoring. - Advanced
geographic analytics. - AI-based assignment.

Keep travel time as a configurable simple allowance or distance-based
estimate. Improve it only after real operating data is available.

------------------------------------------------------------------------

## 7. Data model --- initial entities

Use UUIDs (or another consistent opaque identifier), UTC timestamps for
storage, and `Asia/Amman` for business-time calculations and display.
Store the relevant local appointment date/time and time-zone context so
daylight-saving changes are handled safely.

### Identity and customer

-   `Users` --- identity, normalized mobile, role/type, status,
    created/updated timestamps.
-   `CustomerProfiles` --- user ID, name, email (optional), preferred
    language.
-   `OtpChallenges` --- mobile, provider, purpose, expiry, attempt
    count, verification state; do not store plaintext OTP.
-   `RefreshSessions` --- hashed refresh token, expiry, revocation
    metadata.

### Customer assets

-   `CustomerAddresses` --- customer ID, label, coordinates, address
    details, access instructions, active/default flags.
-   `VehicleCategories` --- name, active flag, sort order.
-   `VehicleMakes` --- name, active flag.
-   `VehicleModels` --- make ID, name, active flag.
-   `VehicleColors` --- name, active flag.
-   `CustomerVehicles` --- customer ID, category, make/model/color,
    year, plate, default flag, status.

### Catalog and promotion

-   `ServiceCategories`
-   `ServicePackages`
-   `PackageTranslations` or localized fields
-   `PackageVehiclePricing` --- package, vehicle category, price,
    duration, effective dates.
-   `ServiceExtras`
-   `ExtraVehiclePricing` --- extra, vehicle category, price, duration.
-   `Coupons` --- code, discount type/value, validity, usage limits,
    eligibility, active flag.
-   `CouponRedemptions` --- coupon, customer, booking, discount
    snapshot.

### Coverage and operations

-   `ServiceAreas` --- name, boundary/polygon, active flag.
-   `BusinessHours` --- weekday, start/end, effective period.
-   `BusinessClosures` --- date/period, reason.
-   `Employees` --- user ID, employee code, status, profile.
-   `EmployeeShifts` --- employee, start/end, shift status.
-   `EmployeeUnavailability` --- employee, start/end, reason, created
    by.
-   `AttendanceRecords` --- employee, shift, actual/adjusted times,
    status, notes, actor.

### Booking and execution

-   `Bookings` --- reference, customer, vehicle, area, address snapshot,
    package snapshot, appointment start/end, status, payment status,
    price/tax/discount snapshots, assigned employee, created timestamps.
-   `BookingExtras` --- booking, extra snapshot, price/duration
    snapshot.
-   `BookingGroups` --- optional grouping key for multiple vehicle
    bookings created in one customer flow.
-   `BookingStatusHistory` --- booking, old/new status, actor,
    timestamp, reason.
-   `BookingAssignmentHistory` --- booking, old/new employee, actor,
    timestamp, reason.
-   `BookingPhotos` --- booking, employee/customer actor, photo type,
    storage key, timestamp, GPS coordinates/accuracy.
-   `EmployeeLocationEvents` --- employee, coordinates, accuracy,
    timestamp; apply retention limits and work-hours restrictions.

### Payments and customer feedback

-   `CashPayments` --- booking, amount, method, employee, status, paid
    timestamp, recorded timestamp.
-   `PaymentAdjustments` --- payment, adjustment type, amount, reason,
    actor, timestamp.
-   `PaymentReceipts` --- booking/payment reference and immutable
    receipt snapshot.
-   `ServiceRatings` --- booking, customer, score, optional comment,
    created timestamp.

### Platform

-   `NotificationTemplates`
-   `NotificationDeliveries`
-   `AppSettings` --- key/value or typed settings, localized values
    where needed.
-   `BrandingSettings` --- app name, logo/assets, colors, typography
    references.
-   `AdminRoles` / `Permissions` if configurable RBAC is required;
    otherwise use a small fixed role set initially.
-   `AuditEvents` --- actor, action, entity type/id, timestamp, reason,
    minimal before/after metadata.

Do not implement all fields/entities on day one. Build migrations
incrementally as features are implemented. Avoid duplicating every
booking field without a clear reason; snapshots are required for values
that must remain historically accurate.

------------------------------------------------------------------------

## 8. REST API outline

Use versioned routes, e.g. `/api/v1`. Return consistent error shapes and
validation messages. Keep controllers thin; business rules belong in
application/domain services.

### Public/customer

-   `POST /auth/otp/request`
-   `POST /auth/otp/verify`
-   `POST /auth/refresh`
-   `POST /auth/logout`
-   `GET /catalog/categories`
-   `GET /catalog/packages`
-   `GET /catalog/packages/{id}`
-   `GET /catalog/vehicle-categories`
-   `GET /coverage/check`
-   `GET /availability`
-   `GET /me`
-   `PATCH /me`
-   `GET /me/addresses`
-   `POST /me/addresses`
-   `PATCH /me/addresses/{id}`
-   `DELETE /me/addresses/{id}` (only if not referenced by an active
    booking; preserve booking snapshots)
-   `GET /me/vehicles`
-   `POST /me/vehicles`
-   `PATCH /me/vehicles/{id}`
-   `GET /coupons/validate`
-   `POST /bookings`
-   `GET /me/bookings`
-   `GET /me/bookings/{id}`
-   `POST /me/bookings/{id}/cancel`
-   `POST /me/bookings/{id}/reschedule`
-   `POST /me/bookings/{id}/ratings`
-   `GET /me/notifications`
-   `GET /me/bookings/{id}/receipt`
-   `GET /contact`

### Employee

-   `POST /employee/auth/login` (or shared auth flow with
    employee-specific policy)
-   `GET /employee/me`
-   `GET /employee/shifts`
-   `GET /employee/bookings`
-   `GET /employee/bookings/{id}`
-   `POST /employee/bookings/{id}/status`
-   `POST /employee/bookings/{id}/photos`
-   `POST /employee/bookings/{id}/cash-payment`
-   `POST /employee/location`
-   `GET /employee/performance-summary`

### Admin

-   `GET /admin/dashboard`
-   CRUD `/admin/service-areas`
-   CRUD `/admin/catalog/categories`
-   CRUD `/admin/catalog/packages`
-   CRUD `/admin/catalog/extras`
-   CRUD `/admin/vehicle-categories`
-   CRUD `/admin/vehicle-makes`
-   CRUD `/admin/vehicle-models`
-   CRUD `/admin/vehicle-colors`
-   CRUD `/admin/coupons`
-   CRUD `/admin/employees`
-   CRUD `/admin/employees/{id}/shifts`
-   CRUD `/admin/employees/{id}/unavailability`
-   CRUD `/admin/employees/{id}/attendance`
-   `GET /admin/bookings`
-   `POST /admin/bookings`
-   `GET /admin/bookings/{id}`
-   `POST /admin/bookings/{id}/assign`
-   `POST /admin/bookings/{id}/cancel`
-   `POST /admin/bookings/{id}/reschedule`
-   `GET /admin/payments/cash`
-   `POST /admin/payments/{id}/adjust`
-   `GET /admin/ratings`
-   `GET /admin/settings`
-   `PATCH /admin/settings`
-   `GET /admin/audit-events`

The endpoint list is a design guide, not a requirement to implement
every route at once. Align exact DTOs and route names during
implementation.

------------------------------------------------------------------------

## 9. Security, privacy, and reliability

-   Use HTTPS in every non-local environment.
-   Hash passwords where passwords are used; hash refresh tokens at
    rest.
-   OTPs must expire, have attempt/rate limits, and be stored hashed or
    otherwise protected. Do not log OTP values.
-   Keep Hivouch and other provider credentials in environment variables
    or a secret manager; never commit secrets.
-   Apply role-based authorization on every protected API.
-   Employees can access only their assigned bookings and permitted
    customer details.
-   Admin actions affecting bookings, assignments, attendance, payments,
    settings, and customer records must be audited.
-   Validate all uploaded files by size, type, and content; use private
    object storage and signed access URLs.
-   Do not store payment card information.
-   Collect employee location only for operational purposes and within
    working periods; define retention and access rules.
-   Minimize personal data in logs and analytics.
-   Add database backups and a tested restore procedure before
    production.
-   Use idempotency keys for booking creation and payment-record
    submission where retries could create duplicates.
-   Use database transactions for booking confirmation, assignment,
    rescheduling, and cash payment recording.
-   Add basic API rate limiting for OTP and authentication endpoints.

------------------------------------------------------------------------

## 10. Localization and branding

Arabic and English should be supported from the beginning across
customer app, employee app, admin dashboard, and notification templates.

-   Arabic uses RTL; English uses LTR.
-   Store translation keys/content rather than hardcoding UI copy.
-   Keep date, time, and currency formatting locale-aware.
-   Branding values (name, logo, colors, typography/assets) should be
    centralized and configurable.
-   Do not hardcode the temporary Najm name or logo throughout the
    applications.
-   Customer and employee can choose their preferred language.

------------------------------------------------------------------------

## 11. Local Mac development setup

Install only the tools needed for the chosen stack:

1.  macOS updates and Xcode command-line tools.
2.  Git and GitHub access.
3.  .NET SDK version selected for the project.
4.  VS Code and C# / .NET extensions.
5.  Flutter SDK and Flutter/Dart extensions.
6.  Xcode for iOS simulator/builds.
7.  Android Studio and Android SDK for Android simulator/builds.
8.  Node.js LTS and package manager for React admin.
9.  Docker Desktop for local PostgreSQL.
10. Postman or equivalent API client.
11. DBeaver or another PostgreSQL GUI.

Use Docker Compose for local PostgreSQL only initially. Do not make
Redis, a message broker, or Kubernetes a prerequisite.

Example local services:

``` yaml
services:
  postgres:
    image: postgres:16
    environment:
      POSTGRES_DB: najm
      POSTGRES_USER: najm_dev
      POSTGRES_PASSWORD: local_dev_password
    ports:
      - "5432:5432"
    volumes:
      - najm_postgres_data:/var/lib/postgresql/data

volumes:
  najm_postgres_data:
```

Use a local `.env` or user secrets for development configuration.
Provide `.env.example` with placeholders only. Never commit real API
keys, OTP provider credentials, signing keys, or production connection
strings.

------------------------------------------------------------------------

## 12. Testing strategy

Prioritize tests for business-critical rules:

### Unit tests

-   Slot lead-time and 14-day horizon.
-   Operating-hour and shift eligibility.
-   Service duration calculation with extras and vehicle category.
-   Employee overlap/travel buffer rules.
-   Coupon validation.
-   Cancellation cutoff.
-   Booking status transition rules.
-   Price snapshot calculation.

### Integration tests

-   Concurrent booking requests cannot overbook one employee/capacity.
-   Booking confirmation and employee assignment are atomic.
-   Rescheduling releases old capacity and reserves new capacity
    atomically.
-   An unavailable employee is excluded from new assignments.
-   Cash payment is recorded once despite request retries.
-   Employee cannot access another employee's booking.
-   Customer cannot edit a confirmed booking's package/location.
-   OTP throttling and expiry work.

### Manual acceptance tests

-   Arabic RTL and English LTR on both mobile apps and dashboard.
-   GPS permission denied / poor accuracy / no signal.
-   Camera permission denied and photo upload retry.
-   Push/WhatsApp provider outage does not corrupt booking state.
-   Cash payment receipt is visible after payment is recorded.

------------------------------------------------------------------------

## 13. Phased implementation plan for GitHub Copilot

**Important:** Do not ask Copilot to generate the entire platform in one
prompt. Work in small, reviewable increments. Before each phase, ask
Copilot to inspect the existing repository and summarize the current
implementation. Require tests and documentation with each feature.

### Phase 0 --- Repository and local foundation

-   Create repository structure and solution.
-   Configure formatting, analyzers, environment configuration, Docker
    Compose PostgreSQL.
-   Add health endpoint, Swagger, logging, and initial CI build/test
    workflow.
-   Add README with exact local setup steps.

### Phase 1 --- Backend foundation and identity

-   Implement database access and migrations.
-   Implement users, roles, customer profiles, OTP abstraction, and
    test/mock OTP provider.
-   Add Hivouch adapter only after API details and credentials are
    supplied.
-   Add authentication/authorization and rate limits.
-   Implement Arabic/English API conventions where applicable.

### Phase 2 --- Catalog, customers, vehicles, and coverage

-   Implement service catalog, packages, extras, vehicle
    categories/pricing.
-   Implement customer profile, addresses, vehicles, and default
    vehicle.
-   Implement service areas and coverage check.
-   Add admin CRUD screens for these modules.

### Phase 3 --- Employees, shifts, and scheduling

-   Implement employee accounts and shifts.
-   Implement availability calculation and fixed-time slot API.
-   Implement same-day one-hour lead time and 14-day horizon.
-   Implement travel/buffer assumptions and basic employee eligibility.
-   Add concurrency-safe capacity reservation and automated assignment.
-   Add focused tests before proceeding.

### Phase 4 --- Booking lifecycle

-   Implement customer booking flow and linked multi-vehicle booking
    flow.
-   Implement booking snapshots, status history, cancellation and
    rescheduling cutoff.
-   Implement admin booking list/details and manual
    assignment/reassignment.
-   Test concurrent booking and rescheduling scenarios.

### Phase 5 --- Employee execution and cash collection

-   Implement employee schedule and assigned-job views.
-   Implement On the Way, Arrived, Service Started, Completed.
-   Implement GPS validation and mandatory in-app before/after camera
    capture.
-   Implement cash payment recording, audit, and customer receipt.
-   Implement admin cash collection view and basic reconciliation
    summaries.

### Phase 6 --- Notifications, ratings, and promotions

-   Implement in-app and push notifications.
-   Add provider adapters for WhatsApp/SMS when configuration is
    available.
-   Add booking reminders and status notifications.
-   Implement coupons/discounts.
-   Implement post-completion customer rating.
-   Add Contact Us content/configuration.

### Phase 7 --- Admin operations and polish

-   Complete service-area, employee, shift, attendance, settings, and
    dashboard flows.
-   Add basic reports and CSV export only where operationally necessary.
-   Add localization, branding configuration, accessibility, and error
    handling.
-   Run full regression and acceptance testing.

### Phase 8 --- Production deployment

Deployment is deliberately last. Choose hosting after the MVP has been
tested locally and the business has selected its preferred provider.

Before launch: - Provision production database and private photo/object
storage. - Configure secrets and provider credentials securely. -
Configure domain, HTTPS, app signing, push certificates, and store
accounts. - Set backups, monitoring, error alerts, and restore test. -
Apply database migrations through a controlled release process. -
Configure production Hivouch/WhatsApp templates and sender details. -
Verify maps API restrictions and billing limits. - Complete
security/privacy review and operational staff training. - Run a small
pilot in selected Amman service areas before expanding coverage.

------------------------------------------------------------------------

## 14. Phase 2 and future scope --- do not build now

### Phase 2 candidates

-   Online payment gateway (e.g. HyperPay), subject to Jordan
    availability and commercial setup.
-   Apple Pay / Google Pay if supported by the selected provider.
-   Customer wallet, top-ups, and refund handling.
-   More sophisticated payment reconciliation.
-   Area-specific pricing/hours/catalog if operations require it.
-   More advanced employee performance and operational reports.
-   Better travel-time estimates and dispatch rules.
-   Additional customer lifecycle and promotional campaign tools.

### Future / only after validated need

-   Loyalty points, rewards, referral programs.
-   Advanced analytics, cohort/retention dashboards, attribution.
-   Route optimization and multi-stop dispatch.
-   Microservices, Kubernetes, distributed messaging, Redis, and complex
    event infrastructure.
-   Fleet/vehicle assignment and maintenance management.
-   Complex CRM or complaint-ticketing module.
-   Predictive scheduling or AI-based dispatch.

Do not implement deferred features as hidden unfinished modules in the
MVP. Keep only clean extension points where they reduce future rework.

------------------------------------------------------------------------

## 15. Copilot working instructions

Use the following instruction at the beginning of each implementation
task:

> Read `CAR_WASH_PLATFORM_ARCHITECTURE.md` and inspect the current
> repository before making changes. Implement only the specific
> phase/task requested. Do not generate the whole platform. Follow the
> modular-monolith architecture and confirmed MVP decisions. Do not add
> Redis, SignalR, microservices, Kubernetes, payment gateway, wallet,
> refunds, loyalty, referral, fleet management, complaint ticketing,
> advanced analytics, or route optimization unless explicitly requested.
> Keep business rules in application/domain services, controllers thin,
> and add unit/integration tests for every critical rule. Use migrations
> for database changes, update API documentation and README, and
> summarize files changed, tests run, and any assumptions. If a
> requirement is ambiguous or conflicts with this document, ask one
> concise question before implementing.

### First Copilot task

> Inspect the repository and the architecture blueprint. Do not
> implement business features yet. Propose the exact solution/project
> structure, local prerequisites, and Phase 0 setup steps. Wait for
> approval before creating files.

------------------------------------------------------------------------

## 16. Open configuration values to confirm during implementation

These are intentionally configurable rather than hardcoded:

-   Appointment start-time interval (e.g. hourly).
-   Travel-time allowance and buffer between jobs.
-   Employee arrival grace period.
-   GPS validation radius (initial suggestion: 100 metres).
-   Before/after photo count and file-size limits.
-   Booking reminder schedule.
-   Coupon limits and eligibility.
-   Cash payment correction/void permissions.
-   Employee/customer contact visibility window.
-   Exact Hivouch API contract, credentials, templates, and WhatsApp
    sender setup.
-   Final production hosting and object-storage provider.

**Implementation rule:** Use sensible defaults for local development,
expose operational settings in the admin dashboard where appropriate,
and avoid blocking MVP development on third-party production
credentials.
