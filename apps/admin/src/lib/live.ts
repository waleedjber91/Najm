import { useQuery } from '@tanstack/react-query';
import { api, query } from '../api/client';
import type { AdminBookingPage, AttendanceDay } from '../api/types';

/**
 * Live counts shared by the dashboard and the sidebar badges. Same query keys and refresh intervals as the
 * dashboard always used, so showing them in two places makes no extra requests.
 */
export function useNeedsAttention(today: string) {
  const url = `/admin/bookings${query({ from: today, needsAttention: 'true', pageSize: 8 })}`;
  return useQuery({ queryKey: ['/admin/bookings', url], queryFn: () => api.get<AdminBookingPage>(url), refetchInterval: 60_000 });
}

export function useAttendanceToday(today: string) {
  return useQuery({
    queryKey: ['/admin/attendance', today],
    queryFn: () => api.get<AttendanceDay>(`/admin/attendance?date=${today}`),
    refetchInterval: 5 * 60_000,
  });
}

/** Today's shifts that had ended (when the sheet was loaded) without an attendance record. */
export function missingAttendance(day: AttendanceDay | undefined, loadedAt: number): number {
  return (day?.shifts ?? []).filter((s) => !s.status && new Date(s.shiftEndsAt).getTime() < loadedAt).length;
}
