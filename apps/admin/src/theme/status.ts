import {
  IconAlertTriangle,
  IconCalendarCheck,
  IconCar,
  IconCircleCheck,
  IconCircleX,
  IconClockHour4,
  IconMapPin,
  IconSparkles,
  IconUserOff,
  IconUserCheck,
  IconClockExclamation,
  IconUserX,
  IconUserQuestion,
  type Icon,
} from '@tabler/icons-react';
import type { AttendanceStatus, BookingStatus } from '../api/types';

export type PaymentStatus = 'Unpaid' | 'Paid';

export interface StatusStyle {
  /** A Mantine colour name, so it adapts to light and dark mode. */
  color: string;
  icon: Icon;
  /** i18next key of the label. */
  labelKey: string;
}

/** One colour and icon per booking status, everywhere (badges, timeline, charts, dispatch board); same as the apps. */
export const bookingStatus: Record<BookingStatus, StatusStyle> = {
  Confirmed: { color: 'blue', icon: IconCalendarCheck, labelKey: 'bookingStatus.Confirmed' },
  OnTheWay: { color: 'indigo', icon: IconCar, labelKey: 'bookingStatus.OnTheWay' },
  Arrived: { color: 'cyan', icon: IconMapPin, labelKey: 'bookingStatus.Arrived' },
  ServiceStarted: { color: 'violet', icon: IconSparkles, labelKey: 'bookingStatus.ServiceStarted' },
  Completed: { color: 'green', icon: IconCircleCheck, labelKey: 'bookingStatus.Completed' },
  Cancelled: { color: 'gray', icon: IconCircleX, labelKey: 'bookingStatus.Cancelled' },
  CustomerUnavailable: { color: 'orange', icon: IconUserOff, labelKey: 'bookingStatus.CustomerUnavailable' },
};

/** Display order (the visit's progress, then the endings). */
export const bookingStatusOrder: BookingStatus[] = [
  'Confirmed',
  'OnTheWay',
  'Arrived',
  'ServiceStarted',
  'Completed',
  'CustomerUnavailable',
  'Cancelled',
];

export const paymentStatus: Record<PaymentStatus, StatusStyle> = {
  Unpaid: { color: 'yellow', icon: IconClockHour4, labelKey: 'bookings.payment.Unpaid' },
  Paid: { color: 'green', icon: IconCircleCheck, labelKey: 'bookings.payment.Paid' },
};

/** Bookings that need an admin (e.g. their employee became unavailable). */
export const attention: StatusStyle = { color: 'orange', icon: IconAlertTriangle, labelKey: 'bookings.needsAttention' };

/** Active / inactive catalogue items, employees, areas… */
export const activeStatus = {
  active: { color: 'green', labelKey: 'common.active' },
  inactive: { color: 'gray', labelKey: 'common.inactive' },
};

/** Attendance of a shift. */
export const attendanceStatus: Record<AttendanceStatus, StatusStyle> = {
  Present: { color: 'green', icon: IconUserCheck, labelKey: 'attendance.statuses.Present' },
  Late: { color: 'orange', icon: IconClockExclamation, labelKey: 'attendance.statuses.Late' },
  Absent: { color: 'red', icon: IconUserX, labelKey: 'attendance.statuses.Absent' },
  Excused: { color: 'gray', icon: IconUserQuestion, labelKey: 'attendance.statuses.Excused' },
};
