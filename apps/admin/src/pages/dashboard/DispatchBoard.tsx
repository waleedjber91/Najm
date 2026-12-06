import { Avatar, Badge, Group, Stack, Text } from '@mantine/core';
import { IconAlertTriangle, IconLayoutKanban } from '@tabler/icons-react';
import { useQuery } from '@tanstack/react-query';
import { useTranslation } from 'react-i18next';
import { Link } from 'react-router';
import { api, query } from '../../api/client';
import type { AdminBookingListItem, AdminBookingPage, AttendanceDay, BookingStatus } from '../../api/types';
import { AttentionBadge, BookingStatusBadge, EmptyState, LoadingSkeleton, ErrorCard, SectionCard } from '../../components/ui';
import { formatTime, initialOf } from '../../lib/format';
import { bookingStatus } from '../../theme/status';
import classes from './Dashboard.module.css';

const pageSize = 200;
/** At most this many pages (1,000 visits) are loaded for the board. */
const maxPages = 5;
const inProgress: BookingStatus[] = ['OnTheWay', 'Arrived', 'ServiceStarted'];

/** Every booking of the day (the list endpoint returns at most 200 per page). */
function useTodaysBookings(today: string) {
  const url = `/admin/bookings${query({ from: today, to: today, pageSize })}`;
  return useQuery({
    queryKey: ['/admin/bookings', url, 'all'],
    queryFn: async () => {
      const first = await api.get<AdminBookingPage>(url);
      const items = [...first.items];
      const pages = Math.min(maxPages, Math.ceil(first.total / pageSize));
      for (let page = 2; page <= pages; page++) {
        const next = await api.get<AdminBookingPage>(`/admin/bookings${query({ from: today, to: today, pageSize, page })}`);
        items.push(...next.items);
      }
      return { items, total: first.total };
    },
    refetchInterval: 60_000,
  });
}

interface Lane {
  key: string;
  name: string;
  code?: string;
  shift?: string;
  attention?: boolean;
  visits: AdminBookingListItem[];
}

/**
 * Today's visits by employee (read only). The first lane holds visits without an employee and visits that need an
 * admin; employees with a shift today but no visits get an empty lane.
 */
export function DispatchBoard({ today, attendance }: { today: string; attendance: AttendanceDay | undefined }) {
  const { t } = useTranslation();
  const bookings = useTodaysBookings(today);

  const all = bookings.data?.items ?? [];
  const visits = all.filter((b) => b.status !== 'Cancelled');
  const cancelled = all.length - visits.length;

  const unassigned: Lane = {
    key: 'attention',
    name: t('dashboard.dispatchUnassigned'),
    attention: true,
    visits: [],
  };
  const lanes = new Map<string, Lane>();
  for (const s of attendance?.shifts ?? []) {
    const lane = lanes.get(s.employeeId) ?? {
      key: s.employeeId,
      name: s.employeeName,
      code: s.employeeCode,
      visits: [],
    };
    const span = `${formatTime(s.shiftStartsAt)}–${formatTime(s.shiftEndsAt)}`;
    lane.shift = lane.shift ? `${lane.shift}, ${span}` : span;
    lanes.set(s.employeeId, lane);
  }
  for (const b of visits) {
    if (!b.employee || b.needsAttention) {
      unassigned.visits.push(b);
      continue;
    }
    const lane = lanes.get(b.employee.id) ?? {
      key: b.employee.id,
      name: b.employee.name,
      code: b.employee.code,
      visits: [],
    };
    lane.visits.push(b);
    lanes.set(b.employee.id, lane);
  }
  const firstStart = (l: Lane) => (l.visits[0] ? new Date(l.visits[0].startsAt).getTime() : Number.MAX_SAFE_INTEGER);
  const employeeLanes = [...lanes.values()].sort((a, b) => firstStart(a) - firstStart(b) || a.name.localeCompare(b.name));
  const shown = unassigned.visits.length > 0 ? [unassigned, ...employeeLanes] : employeeLanes;

  return (
    <SectionCard
      title={t('dashboard.dispatch')}
      description={t('dashboard.dispatchHint')}
      icon={<IconLayoutKanban size={18} />}
      actions={
        cancelled > 0 && (
          <Text size="xs" c="dimmed">
            {t('dashboard.cancelledHidden', { count: cancelled })}
          </Text>
        )
      }
    >
      {bookings.isPending ? (
        <LoadingSkeleton kind="cards" />
      ) : bookings.isError ? (
        <ErrorCard message={bookings.error.message} onRetry={() => void bookings.refetch()} />
      ) : shown.length === 0 ? (
        <EmptyState compact icon={<IconLayoutKanban size={20} />} title={t('dashboard.dispatchEmpty')} />
      ) : (
        <>
          <div className={classes.board}>
            {shown.map((lane) => (
              <LaneColumn key={lane.key} lane={lane} />
            ))}
          </div>
          {bookings.data.total > bookings.data.items.length && (
            <Text size="xs" c="dimmed" mt="xs">
              {t('dashboard.dispatchTruncated', {
                shown: bookings.data.items.length,
                total: bookings.data.total,
              })}
            </Text>
          )}
        </>
      )}
    </SectionCard>
  );
}

function LaneColumn({ lane }: { lane: Lane }) {
  const { t } = useTranslation();
  return (
    <section className={`${classes.lane} ${lane.attention ? classes.laneAttention : ''}`} aria-label={lane.name}>
      <Group gap="xs" wrap="nowrap" mb="xs" px={2}>
        {lane.attention ? (
          <Avatar size={30} radius="xl" color="orange" variant="light">
            <IconAlertTriangle size={16} />
          </Avatar>
        ) : (
          <Avatar size={30} radius="xl" color="brand" variant="light">
            {initialOf(lane.name)}
          </Avatar>
        )}
        <Stack gap={0} style={{ minWidth: 0, flex: 1 }}>
          <Text size="sm" fw={600} truncate>
            {lane.name}
          </Text>
          {(lane.code || lane.shift) && (
            <Text size="xs" c="dimmed" truncate dir="auto">
              {[lane.code, lane.shift].filter(Boolean).join(' · ')}
            </Text>
          )}
        </Stack>
        <Badge
          size="sm"
          variant="default"
          circle={lane.visits.length < 10}
          aria-label={t('dashboard.visitsCount', { count: lane.visits.length })}
        >
          {lane.visits.length}
        </Badge>
      </Group>
      <Stack gap={6}>
        {lane.visits.map((b) => (
          <VisitCard key={b.id} visit={b} />
        ))}
        {lane.visits.length === 0 && (
          <Text size="xs" c="dimmed" ta="center" py="sm">
            {t('dashboard.laneEmpty')}
          </Text>
        )}
      </Stack>
    </section>
  );
}

function VisitCard({ visit: b }: { visit: AdminBookingListItem }) {
  const { t } = useTranslation();
  const style = bookingStatus[b.status];
  const active = inProgress.includes(b.status);
  const time = `${formatTime(b.startsAt)}–${formatTime(b.endsAt)}`;
  return (
    <Link
      to={`/bookings/${b.id}`}
      className={`${classes.visit} ${active ? classes.visitActive : ''}`}
      style={{
        ['--visit-color' as string]: `var(--mantine-color-${style.color}-filled)`,
      }}
      aria-label={`${b.reference}, ${time}, ${t(style.labelKey)}`}
    >
      <Group justify="space-between" gap={6} wrap="nowrap">
        <Text size="sm" fw={700} dir="ltr" className="tabular">
          {time}
        </Text>
        <BookingStatusBadge status={b.status} size="xs" />
      </Group>
      <Text size="xs" ff="var(--app-mono)" c="dimmed" mt={2}>
        {b.reference}
      </Text>
      <Text size="xs" mt={4} truncate>
        {b.serviceArea} · {b.package}
      </Text>
      <Text size="xs" c="dimmed" truncate>
        {b.vehicle} · <span dir="ltr">{b.plateNumber}</span>
      </Text>
      {b.needsAttention && (
        <Group mt={6}>
          <AttentionBadge reason={b.attentionReason} size="xs" />
        </Group>
      )}
      {!b.employee && !b.needsAttention && (
        <Text size="xs" c="orange" fw={600} mt={4}>
          {t('common.unassigned')}
        </Text>
      )}
    </Link>
  );
}
