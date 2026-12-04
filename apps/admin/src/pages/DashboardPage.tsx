import { Anchor, Card, Group, List, SimpleGrid, Stack, Text, ThemeIcon, Title } from '@mantine/core';
import { IconAlertTriangle, IconCalendarEvent, IconCash, IconCircleCheck, IconCircleDashed, IconClipboardCheck, IconUsers } from '@tabler/icons-react';
import { useQuery } from '@tanstack/react-query';
import type { ReactNode } from 'react';
import { useTranslation } from 'react-i18next';
import { Link } from 'react-router';
import { api, query } from '../api/client';
import type { AdminBookingPage, AttendanceDay, BookingSummary, CashSummary, Employee, Lookup, Package, ServiceArea } from '../api/types';
import { AttentionBadge } from '../components/bookings';
import { businessToday, formatDateTime, formatMoney } from '../lib/format';

function Stat({ label, value, icon, to, color }: { label: string; value: ReactNode; icon: ReactNode; to?: string; color?: string }) {
  const body = (
      <Group justify="space-between">
        <div>
          <Text size="sm" c="dimmed">
            {label}
          </Text>
          <Text fz={28} fw={700} component="div">
            {value}
          </Text>
        </div>
        <ThemeIcon size={44} variant="light" radius="md" color={color}>
          {icon}
        </ThemeIcon>
      </Group>
  );
  return to ? (
    <Card withBorder component={Link} to={to} style={{ textDecoration: 'none' }}>
      {body}
    </Card>
  ) : (
    <Card withBorder>{body}</Card>
  );
}

export function DashboardPage() {
  const { t } = useTranslation();
  const employees = useQuery({ queryKey: ['/admin/employees'], queryFn: () => api.get<Employee[]>('/admin/employees') });
  const areas = useQuery({ queryKey: ['/admin/service-areas'], queryFn: () => api.get<ServiceArea[]>('/admin/service-areas') });
  const packages = useQuery({ queryKey: ['/admin/catalog/packages'], queryFn: () => api.get<Package[]>('/admin/catalog/packages') });
  const vehicleCategories = useQuery({
    queryKey: ['/admin/vehicle-categories'],
    queryFn: () => api.get<Lookup[]>('/admin/vehicle-categories'),
  });

  const today = businessToday();
  const summary = useQuery({
    queryKey: ['/admin/bookings/summary', today],
    queryFn: () => api.get<BookingSummary>(`/admin/bookings/summary?date=${today}`),
    refetchInterval: 60_000,
  });
  const cash = useQuery({
    queryKey: ['/admin/payments/cash', 'summary', today],
    queryFn: () => api.get<CashSummary>(`/admin/payments/cash/summary?from=${today}&to=${today}`),
    refetchInterval: 60_000,
  });
  const active = summary.data ? summary.data.total - (summary.data.byStatus.Cancelled ?? 0) : '…';

  const count = <T extends { isActive: boolean }>(data: T[] | undefined) => (data ? data.filter((x) => x.isActive).length : '…');

  const checklist = [
    { done: (areas.data ?? []).some((a) => a.isActive), label: t('dashboard.setupAreas'), to: '/service-areas' },
    { done: (vehicleCategories.data ?? []).some((c) => c.isActive), label: t('dashboard.setupVehicles'), to: '/vehicles/categories' },
    {
      done: (packages.data ?? []).some((p) => p.isActive && p.prices.length > 0),
      label: t('dashboard.setupPackages'),
      to: '/catalog/packages',
    },
    { done: (employees.data ?? []).some((e) => e.isActive), label: t('dashboard.setupEmployees'), to: '/employees' },
  ];

  return (
    <>
      <Title order={2} mb="md">
        {t('dashboard.welcome')}
      </Title>
      <SimpleGrid cols={{ base: 1, sm: 2, lg: 4 }} mb="lg">
        <Stat label={t('dashboard.todayBookings')} value={active} icon={<IconCalendarEvent />} to={`/bookings?from=${today}&to=${today}`} />
        <Stat
          label={t('dashboard.needsAttention')}
          value={summary.data?.needsAttention ?? '…'}
          icon={<IconAlertTriangle />}
          color={summary.data?.needsAttention ? 'orange' : 'gray'}
          to="/bookings?needsAttention=true"
        />
        <Stat label={t('dashboard.activeEmployees')} value={count(employees.data)} icon={<IconUsers />} to="/employees" />
        <Stat
          label={t('dashboard.cashToday')}
          value={cash.data ? formatMoney(cash.data.totals.confirmedAmount) : '…'}
          icon={<IconCash />}
          color="green"
          to="/payments"
        />
      </SimpleGrid>

      <SimpleGrid cols={{ base: 1, lg: 2 }}>
      <NeedsAttention today={today} />
      <Card withBorder>
        <Title order={4} mb="sm">
          {t('dashboard.setup')}
        </Title>
        <List spacing="sm" center>
          {checklist.map((item) => (
            <List.Item
              key={item.to}
              icon={
                <ThemeIcon color={item.done ? 'green' : 'gray'} variant="light" radius="xl" size={24}>
                  {item.done ? <IconCircleCheck size={16} /> : <IconCircleDashed size={16} />}
                </ThemeIcon>
              }
            >
              <Text component={Link} to={item.to} td={item.done ? 'line-through' : undefined} c={item.done ? 'dimmed' : undefined}>
                {item.label}
              </Text>
            </List.Item>
          ))}
        </List>
      </Card>
      </SimpleGrid>
    </>
  );
}

/** Upcoming bookings flagged for an admin, and today's finished shifts still without attendance. */
function NeedsAttention({ today }: { today: string }) {
  const { t } = useTranslation();
  const url = `/admin/bookings${query({ from: today, needsAttention: 'true', pageSize: 8 })}`;
  const bookings = useQuery({ queryKey: ['/admin/bookings', url], queryFn: () => api.get<AdminBookingPage>(url), refetchInterval: 60_000 });
  const attendance = useQuery({
    queryKey: ['/admin/attendance', today],
    queryFn: () => api.get<AttendanceDay>(`/admin/attendance?date=${today}`),
    refetchInterval: 5 * 60_000,
  });
  // Shifts that had ended when the sheet was loaded (refreshed every few minutes).
  const loadedAt = attendance.dataUpdatedAt;
  const missing = (attendance.data?.shifts ?? []).filter((s) => !s.status && new Date(s.shiftEndsAt).getTime() < loadedAt).length;
  const items = bookings.data?.items ?? [];

  return (
    <Card withBorder>
      <Group justify="space-between" mb="sm">
        <Title order={4}>{t('attention.title')}</Title>
        {(bookings.data?.total ?? 0) > items.length && (
          <Anchor component={Link} to="/bookings?needsAttention=true" size="sm">
            {t('attention.viewAll')}
          </Anchor>
        )}
      </Group>
      <Stack gap="xs">
        {items.map((b) => (
          <Group key={b.id} justify="space-between" wrap="nowrap">
            <div>
              <Anchor component={Link} to={`/bookings/${b.id}`} ff="monospace" size="sm">
                {b.reference}
              </Anchor>
              <Text size="xs" c="dimmed">
                {formatDateTime(b.startsAt)} · {b.serviceArea}
              </Text>
            </div>
            <AttentionBadge reason={b.attentionReason} />
          </Group>
        ))}
        {missing > 0 && (
          <Group gap="xs">
            <ThemeIcon size={24} variant="light" color="orange">
              <IconClipboardCheck size={16} />
            </ThemeIcon>
            <Anchor component={Link} to="/attendance" size="sm">
              {t('attention.attendanceMissing', { count: missing })}
            </Anchor>
          </Group>
        )}
        {bookings.isSuccess && items.length === 0 && missing === 0 && <Text c="dimmed">{t('attention.empty')}</Text>}
      </Stack>
    </Card>
  );
}
