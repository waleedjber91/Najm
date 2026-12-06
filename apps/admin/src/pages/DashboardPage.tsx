import { Grid, SimpleGrid, Stack } from '@mantine/core';
import { IconAlertTriangle, IconCalendarEvent, IconCash, IconCircleCheck, IconUsers } from '@tabler/icons-react';
import { useQuery } from '@tanstack/react-query';
import dayjs from 'dayjs';
import { useTranslation } from 'react-i18next';
import { api, query } from '../api/client';
import type { BookingSummary, CashSummary, Employee, Lookup, OperationsReport, Package, ServiceArea } from '../api/types';
import { PageHeader, StatCard } from '../components/ui';
import { businessToday, formatMoney } from '../lib/format';
import { missingAttendance, useAttendanceToday, useNeedsAttention } from '../lib/live';
import { DispatchBoard } from './dashboard/DispatchBoard';
import { LastSevenDays, NeedsAttentionList, SetupChecklist, StatusMix } from './dashboard/widgets';

const notCancelled = (s: BookingSummary | undefined) => (s ? s.total - (s.byStatus.Cancelled ?? 0) : undefined);
const signedMoney = (v: number) => `${v > 0 ? '+' : v < 0 ? '−' : ''}${formatMoney(Math.abs(v))}`;

export function DashboardPage() {
  const { t } = useTranslation();
  const today = businessToday();
  const yesterday = dayjs(today).subtract(1, 'day').format('YYYY-MM-DD');
  const weekStart = dayjs(today).subtract(6, 'day').format('YYYY-MM-DD');

  const employees = useQuery({
    queryKey: ['/admin/employees'],
    queryFn: () => api.get<Employee[]>('/admin/employees'),
  });
  const areas = useQuery({
    queryKey: ['/admin/service-areas'],
    queryFn: () => api.get<ServiceArea[]>('/admin/service-areas'),
  });
  const packages = useQuery({
    queryKey: ['/admin/catalog/packages'],
    queryFn: () => api.get<Package[]>('/admin/catalog/packages'),
  });
  const vehicleCategories = useQuery({
    queryKey: ['/admin/vehicle-categories'],
    queryFn: () => api.get<Lookup[]>('/admin/vehicle-categories'),
  });

  const summary = useQuery({
    queryKey: ['/admin/bookings/summary', today],
    queryFn: () => api.get<BookingSummary>(`/admin/bookings/summary?date=${today}`),
    refetchInterval: 60_000,
  });
  const summaryYesterday = useQuery({
    queryKey: ['/admin/bookings/summary', yesterday],
    queryFn: () => api.get<BookingSummary>(`/admin/bookings/summary?date=${yesterday}`),
  });
  const cash = useQuery({
    queryKey: ['/admin/payments/cash', 'summary', today],
    queryFn: () => api.get<CashSummary>(`/admin/payments/cash/summary?from=${today}&to=${today}`),
    refetchInterval: 60_000,
  });
  const cashWeek = useQuery({
    queryKey: ['/admin/payments/cash', 'summary', weekStart, today],
    queryFn: () => api.get<CashSummary>(`/admin/payments/cash/summary${query({ from: weekStart, to: today })}`),
    refetchInterval: 5 * 60_000,
  });
  // Same range and key as the Reports page opens with, so the two share the cached report.
  const dates = query({ from: weekStart, to: today });
  const report = useQuery({
    queryKey: ['/admin/reports/operations', dates],
    queryFn: () => api.get<OperationsReport>(`/admin/reports/operations${dates}`),
    refetchInterval: 5 * 60_000,
  });
  const attention = useNeedsAttention(today);
  const attendance = useAttendanceToday(today);

  // KPIs and their change since yesterday.
  const booked = notCancelled(summary.data);
  const bookedYesterday = notCancelled(summaryYesterday.data);
  const completed = summary.data?.byStatus.Completed ?? 0;
  const completedYesterday = summaryYesterday.data?.byStatus.Completed ?? 0;
  const bookedTrend = report.data?.byDay.map((d) => d.bookings - d.cancelled);
  const cashByDay = new Map((cashWeek.data?.byDate ?? []).map((d) => [d.date, d.amount]));
  const cashTrend = cashWeek.data
    ? Array.from({ length: 7 }, (_, i) => cashByDay.get(dayjs(weekStart).add(i, 'day').format('YYYY-MM-DD')) ?? 0)
    : undefined;
  const cashToday = cash.data?.totals.confirmedAmount;
  const activeEmployees = employees.data?.filter((e) => e.isActive).length;
  const onShift = new Set((attendance.data?.shifts ?? []).map((s) => s.employeeId)).size;

  const checklist = [
    {
      done: (areas.data ?? []).some((a) => a.isActive),
      label: t('dashboard.setupAreas'),
      to: '/service-areas',
    },
    {
      done: (vehicleCategories.data ?? []).some((c) => c.isActive),
      label: t('dashboard.setupVehicles'),
      to: '/vehicles/categories',
    },
    {
      done: (packages.data ?? []).some((p) => p.isActive && p.prices.length > 0),
      label: t('dashboard.setupPackages'),
      to: '/catalog/packages',
    },
    {
      done: (employees.data ?? []).some((e) => e.isActive),
      label: t('dashboard.setupEmployees'),
      to: '/employees',
    },
  ];
  const setupLoaded = areas.isSuccess && vehicleCategories.isSuccess && packages.isSuccess && employees.isSuccess;

  return (
    <>
      <PageHeader title={t('dashboard.title')} subtitle={dayjs(today).format('dddd D MMMM YYYY')} />
      <SetupChecklist items={checklist} loaded={setupLoaded} />

      <SimpleGrid cols={{ base: 1, xs: 2, md: 3, xl: 5 }} spacing="md" mb="lg">
        <StatCard
          label={t('dashboard.todayBookings')}
          value={booked ?? '…'}
          icon={<IconCalendarEvent size={20} />}
          delta={booked !== undefined && bookedYesterday !== undefined ? { value: booked - bookedYesterday } : undefined}
          sparkline={bookedTrend}
          to={`/bookings?from=${today}&to=${today}`}
        />
        <StatCard
          label={t('dashboard.completedToday')}
          value={summary.data ? completed : '…'}
          icon={<IconCircleCheck size={20} />}
          color="green"
          delta={summary.data && summaryYesterday.data ? { value: completed - completedYesterday } : undefined}
          to={`/bookings?from=${today}&to=${today}&status=Completed`}
        />
        <StatCard
          label={t('dashboard.needsAttention')}
          value={summary.data?.needsAttention ?? '…'}
          icon={<IconAlertTriangle size={20} />}
          color={summary.data?.needsAttention ? 'orange' : 'gray'}
          hint={t('dashboard.needsAttentionHint')}
          to="/bookings?needsAttention=true"
        />
        <StatCard
          label={t('dashboard.cashToday')}
          value={cashToday !== undefined ? formatMoney(cashToday) : '…'}
          icon={<IconCash size={20} />}
          color="green"
          delta={cashTrend && cashToday !== undefined ? { value: cashToday - cashTrend[5], format: signedMoney } : undefined}
          sparkline={cashTrend}
          to="/payments"
        />
        <StatCard
          label={t('dashboard.activeEmployees')}
          value={activeEmployees ?? '…'}
          icon={<IconUsers size={20} />}
          color="indigo"
          hint={attendance.data ? t('dashboard.onShiftToday', { count: onShift }) : undefined}
          to="/employees"
        />
      </SimpleGrid>

      <Grid gap="md" mb="md">
        <Grid.Col span={{ base: 12, lg: 8 }}>
          <DispatchBoard today={today} attendance={attendance.data} />
        </Grid.Col>
        <Grid.Col span={{ base: 12, lg: 4 }}>
          <Stack gap="md">
            <StatusMix summary={summary.data} />
            <NeedsAttentionList
              page={attention.data}
              missingShifts={missingAttendance(attendance.data, attendance.dataUpdatedAt)}
            />
          </Stack>
        </Grid.Col>
      </Grid>

      <LastSevenDays report={report.data} isError={report.isError} onRetry={() => void report.refetch()} />
    </>
  );
}
