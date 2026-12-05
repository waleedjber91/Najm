// Shapes of the Najm REST API used by the admin app (see docs/api/*.md and /openapi/v1.json).

export type Guid = string;

export interface AuthUser {
  id: Guid;
  mobile: string;
  role: 'Customer' | 'Employee' | 'Admin';
  isNewUser: boolean;
}

export interface AuthResponse {
  accessToken: string;
  accessTokenExpiresAt: string;
  refreshToken: string;
  refreshTokenExpiresAt: string;
  user: AuthUser;
}

export interface Bilingual {
  nameEn: string;
  nameAr: string;
}

export interface Lookup extends Bilingual {
  id: Guid;
  sortOrder: number;
  isActive: boolean;
  /** Vehicle makes only: path of the uploaded logo on the API, or null. */
  logoUrl?: string | null;
}

export interface LookupBody {
  nameEn: string;
  nameAr: string;
  sortOrder: number;
  isActive: boolean;
}

export interface VehicleModel extends Lookup {
  makeId: Guid;
}

export interface Price {
  vehicleCategoryId: Guid;
  price: number;
  durationMinutes: number;
}

export interface Feature {
  en: string;
  ar: string;
}

export interface Package extends Bilingual {
  id: Guid;
  categoryId: Guid;
  descriptionEn: string | null;
  descriptionAr: string | null;
  imageUrl: string | null;
  features: Feature[];
  sortOrder: number;
  isActive: boolean;
  prices: Price[];
}

export type PackageBody = Omit<Package, 'id'>;

export interface Extra extends Bilingual {
  id: Guid;
  descriptionEn: string | null;
  descriptionAr: string | null;
  sortOrder: number;
  isActive: boolean;
  prices: Price[];
}

export type ExtraBody = Omit<Extra, 'id'>;

export interface GeoPoint {
  latitude: number;
  longitude: number;
}

export interface ServiceArea extends Bilingual {
  id: Guid;
  boundary: GeoPoint[];
  isActive: boolean;
  updatedAt: string;
}

export type ServiceAreaBody = Omit<ServiceArea, 'id' | 'updatedAt'>;

export interface Employee {
  id: Guid;
  userId: Guid;
  employeeCode: string;
  fullName: string;
  mobile: string;
  isActive: boolean;
}

export interface Shift {
  id: Guid;
  employeeId: Guid;
  startsAt: string;
  endsAt: string;
  notes: string | null;
}

export interface Unavailability {
  id: Guid;
  employeeId: Guid;
  startsAt: string;
  endsAt: string;
  reason: string;
}

export type DayOfWeek = 'Sunday' | 'Monday' | 'Tuesday' | 'Wednesday' | 'Thursday' | 'Friday' | 'Saturday';

export const daysOfWeek: DayOfWeek[] = ['Sunday', 'Monday', 'Tuesday', 'Wednesday', 'Thursday', 'Friday', 'Saturday'];

export interface DayHours {
  day: DayOfWeek;
  isOpen: boolean;
  opensAt: string;
  closesAt: string;
}

export interface SchedulingSettings {
  weeklyHours: DayHours[];
  slotIntervalMinutes: number;
  minimumLeadTimeMinutes: number;
  bookingHorizonDays: number;
  bufferMinutes: number;
  averageSpeedKmh: number;
  roadDistanceFactor: number;
  minimumTravelMinutes: number;
  maximumTravelMinutes: number;
  customerChangeCutoffMinutes: number;
}

export interface Closure {
  id: Guid;
  startDate: string;
  endDate: string;
  reason: string;
}

export interface Availability {
  date: string;
  timeZone: string;
  serviceAreaId: Guid;
  durationMinutes: number;
  totalPrice: number;
  slots: { startsAt: string; endsAt: string }[];
}

/** Roster changes report bookings that no longer fit: moved to another employee, or flagged for an admin. */
export interface WithImpact {
  affectedReservations: number;
  reassigned: number;
  needsAttention: number;
}

// ---- customers ----

export interface NamedRef {
  id: Guid;
  name: string;
}

export interface CustomerSummary {
  id: Guid;
  mobile: string;
  fullName: string | null;
  isActive: boolean;
  createdAt: string;
}

export interface CustomerVehicle {
  id: Guid;
  vehicleCategory: NamedRef;
  make: NamedRef;
  model: NamedRef;
  color: NamedRef;
  year: number;
  plateNumber: string;
  isDefault: boolean;
}

export interface CustomerAddress {
  id: Guid;
  label: string;
  latitude: number;
  longitude: number;
  street: string | null;
  buildingNumber: string | null;
  floor: string | null;
  apartment: string | null;
  landmark: string | null;
  accessInstructions: string | null;
  gateCode: string | null;
  parkingDetails: string | null;
  isDefault: boolean;
}

export interface CustomerDetail extends CustomerSummary {
  preferredLanguage: string;
  vehicles: CustomerVehicle[];
  addresses: CustomerAddress[];
}

// ---- bookings ----

export type BookingStatus = 'Confirmed' | 'OnTheWay' | 'Arrived' | 'ServiceStarted' | 'Completed' | 'Cancelled' | 'CustomerUnavailable';
export const bookingStatuses: BookingStatus[] = ['Confirmed', 'OnTheWay', 'Arrived', 'ServiceStarted', 'Completed', 'Cancelled', 'CustomerUnavailable'];
export type ActorRole = 'System' | 'Customer' | 'Admin' | 'Employee';
export type AssignmentChangeKind = 'Assigned' | 'Reassigned' | 'Rescheduled' | 'Flagged' | 'Released';

export interface PersonRef {
  id: Guid;
  name: string | null;
  mobile: string | null;
}

export interface EmployeeRef {
  id: Guid;
  code: string;
  name: string;
}

export interface Booking {
  id: Guid;
  reference: string;
  groupId: Guid;
  status: BookingStatus;
  paymentStatus: 'Unpaid' | 'Paid';
  startsAt: string;
  endsAt: string;
  durationMinutes: number;
  totalPrice: number;
  vehicle: { id: Guid; plateNumber: string; year: number; category: string; make: string; model: string; color: string };
  location: {
    latitude: number;
    longitude: number;
    serviceAreaId: Guid;
    serviceArea: string;
    addressId: Guid | null;
    label: string | null;
    street: string | null;
    buildingNumber: string | null;
    floor: string | null;
    apartment: string | null;
    landmark: string | null;
    accessInstructions: string | null;
    gateCode: string | null;
    parkingDetails: string | null;
    notes: string | null;
  };
  lines: { kind: 'Package' | 'Extra'; itemId: Guid; name: string; price: number; durationMinutes: number }[];
  notes: string | null;
  canChange: boolean;
  changeDeadline: string;
  createdAt: string;
  cancelledAt: string | null;
  onTheWayAt: string | null;
  arrivedAt: string | null;
  serviceStartedAt: string | null;
  completedAt: string | null;
  subtotal: number;
  discount: number;
  couponCode: string | null;
}

export interface BookingPhoto {
  id: Guid;
  kind: 'Before' | 'After';
  /** Signed, short-lived link relative to the API host. */
  url: string;
  capturedAt: string;
  uploadedAt: string;
  latitude: number | null;
  longitude: number | null;
  accuracyMeters: number | null;
  distanceMeters: number | null;
}

export interface Arrival {
  latitude: number | null;
  longitude: number | null;
  accuracyMeters: number | null;
  distanceMeters: number | null;
  overridden: boolean;
  overrideReason: string | null;
}

export interface AdminBookingListItem {
  id: Guid;
  reference: string;
  groupId: Guid;
  startsAt: string;
  endsAt: string;
  status: BookingStatus;
  paymentStatus: 'Unpaid' | 'Paid';
  customer: PersonRef;
  plateNumber: string;
  vehicle: string;
  serviceArea: string;
  package: string;
  totalPrice: number;
  employee: EmployeeRef | null;
  needsAttention: boolean;
  attentionReason: string | null;
}

export interface AdminBooking {
  booking: Booking;
  customer: PersonRef;
  employee: EmployeeRef | null;
  needsAttention: boolean;
  attentionReason: string | null;
  cancellationReason: string | null;
  statusHistory: { from: BookingStatus | null; to: BookingStatus; actorRole: ActorRole; actorUserId: Guid | null; reason: string | null; at: string }[];
  assignmentHistory: {
    kind: AssignmentChangeKind;
    fromEmployee: EmployeeRef | null;
    toEmployee: EmployeeRef | null;
    fromStartsAt: string | null;
    toStartsAt: string | null;
    actorRole: ActorRole;
    actorUserId: Guid | null;
    reason: string | null;
    at: string;
  }[];
  arrival: Arrival | null;
  photos: BookingPhoto[];
  rating: Rating | null;
}

export interface AdminBookingPage {
  items: AdminBookingListItem[];
  total: number;
  page: number;
  pageSize: number;
}

export interface BookingSummary {
  date: string;
  total: number;
  byStatus: Partial<Record<BookingStatus, number>>;
  needsAttention: number;
}

// ---- payments ----

export interface EmployeeRefFull {
  id: Guid;
  code: string;
  name: string;
}

export interface CashPayment {
  id: Guid;
  bookingId: Guid;
  bookingReference: string;
  amount: number;
  currency: string;
  method: 'Cash';
  status: 'Confirmed' | 'Voided';
  collectedAt: string;
  recordedBy: 'Employee' | 'Admin';
  note: string | null;
  receiptNumber: string;
  voidedAt: string | null;
  voidReason: string | null;
  employee: EmployeeRefFull | null;
  customerName: string | null;
}

export interface CashTotals {
  confirmedCount: number;
  confirmedAmount: number;
  voidedCount: number;
}

export interface CashPage {
  items: CashPayment[];
  total: number;
  page: number;
  pageSize: number;
  totals: CashTotals;
}

export interface CashSummary {
  from: string;
  to: string;
  totals: CashTotals;
  byEmployee: { employee: EmployeeRefFull | null; employeeId: Guid; count: number; amount: number }[];
  byDate: { date: string; count: number; amount: number }[];
}

export interface ServiceSettings {
  arrivalRadiusMeters: number;
  maxGpsAccuracyMeters: number;
  minBeforePhotos: number;
  minAfterPhotos: number;
  maxPhotosPerKind: number;
  maxPhotoSizeMb: number;
  onTheWayLeadMinutes: number;
  contactVisibleBeforeMinutes: number;
}

// ---- engagement: notifications, coupons, ratings, contact ----

export interface LocalizedText {
  en: string;
  ar: string;
}

export type NotificationChannel = 'Push' | 'WhatsApp' | 'Sms';
export type DeliveryStatus = 'Pending' | 'Sent' | 'Failed' | 'Skipped';

export interface NotificationTemplate {
  event: string;
  audience: 'Customer' | 'Employee';
  placeholders: string[];
  title: LocalizedText;
  body: LocalizedText;
  inApp: boolean;
  push: boolean;
  whatsApp: boolean;
  sms: boolean;
  isCustomized: boolean;
  defaultTitle: LocalizedText;
  defaultBody: LocalizedText;
}

export type NotificationTemplateBody = Pick<NotificationTemplate, 'title' | 'body' | 'inApp' | 'push' | 'whatsApp' | 'sms'>;

export interface NotificationSettings {
  firstReminderMinutes: number;
  secondReminderMinutes: number;
  /** Which channels have a provider configured on the server. */
  channels: { push: boolean; whatsApp: boolean; sms: boolean };
}

export interface Delivery {
  id: Guid;
  notificationId: Guid;
  event: string;
  audience: 'Customer' | 'Employee';
  title: string | null;
  channel: NotificationChannel;
  status: DeliveryStatus;
  attempts: number;
  recipient: string | null;
  userMobile: string | null;
  lastError: string | null;
  createdAt: string;
  sentAt: string | null;
  nextAttemptAt: string;
}

export interface DeliveryPage {
  items: Delivery[];
  total: number;
  page: number;
  pageSize: number;
}

export interface ContactInfo {
  whatsApp: string | null;
  phone: string | null;
  email: string | null;
  website: string | null;
  address: LocalizedText | null;
  workingHours: LocalizedText | null;
  message: LocalizedText | null;
  updatedAt?: string;
}

export type DiscountType = 'Percentage' | 'FixedAmount';

export interface CouponBody {
  description: LocalizedText | null;
  discountType: DiscountType;
  value: number;
  maxDiscount: number | null;
  minSubtotal: number | null;
  validFrom: string | null;
  validTo: string | null;
  maxRedemptions: number | null;
  maxPerCustomer: number | null;
  firstBookingOnly: boolean;
  isActive: boolean;
}

export interface Coupon extends CouponBody {
  id: Guid;
  code: string;
  redemptions: number;
  createdAt: string;
}

export interface Rating {
  score: number;
  comment: string | null;
  createdAt: string;
}

export interface RatingItem extends Rating {
  bookingId: Guid;
  reference: string;
  startsAt: string;
  customer: PersonRef;
  employee: EmployeeRef | null;
}

export interface RatingPage {
  items: RatingItem[];
  total: number;
  page: number;
  pageSize: number;
  summary: { count: number; average: number | null; distribution: number[] };
}

export interface Quote {
  items: { vehicleId: Guid; durationMinutes: number; subtotal: number; discount: number; total: number }[];
  subtotal: number;
  discount: number;
  total: number;
  couponCode: string | null;
}

// ---- admin operations (phase 7) ----

export type AttendanceStatus = 'Present' | 'Late' | 'Absent' | 'Excused';
export const attendanceStatuses: AttendanceStatus[] = ['Present', 'Late', 'Absent', 'Excused'];

export interface AttendanceRow {
  shiftId: Guid;
  employeeId: Guid;
  employeeCode: string;
  employeeName: string;
  shiftStartsAt: string;
  shiftEndsAt: string;
  status: AttendanceStatus | null;
  actualStart: string | null;
  actualEnd: string | null;
  lateMinutes: number | null;
  notes: string | null;
  adjustmentReason: string | null;
  adjustments: number;
  updatedAt: string | null;
}

export interface AttendanceCounts {
  shifts: number;
  recorded: number;
  present: number;
  late: number;
  absent: number;
  excused: number;
}

export interface AttendanceDay {
  date: string;
  counts: AttendanceCounts;
  shifts: AttendanceRow[];
}

export interface AttendanceHistory {
  from: string;
  to: string;
  counts: AttendanceCounts;
  shifts: AttendanceRow[];
}

export interface ReportLine {
  key: string;
  name: string;
  bookings: number;
  completed: number;
  cancelled: number;
  customerUnavailable: number;
  open: number;
  revenue: number;
  discounts: number;
  collected: number;
  ratings: number;
  averageRating: number | null;
  averageTicket: number;
  completionRate: number;
}

export interface OperationsReport {
  from: string;
  to: string;
  totals: ReportLine;
  byDay: ReportLine[];
  byEmployee: ReportLine[];
  byArea: ReportLine[];
  byPackage: ReportLine[];
}

export interface AuditEvent {
  id: Guid;
  occurredAt: string;
  actorId: Guid | null;
  actorMobile: string | null;
  action: string;
  entityType: string;
  entityId: string | null;
  method: string;
  path: string;
  statusCode: number;
  reason: string | null;
  details: string | null;
}

export interface AuditPage {
  items: AuditEvent[];
  total: number;
  page: number;
  pageSize: number;
}

export interface Branding {
  appName: { en: string; ar: string };
  primaryColor: string;
  logoUrl: string | null;
  defaultLanguage: 'ar' | 'en';
  updatedAt: string | null;
}
