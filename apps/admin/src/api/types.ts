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

/** Responses of roster changes report jobs that no longer fit (reassignment comes with bookings). */
export interface WithImpact {
  affectedReservations: number;
}
