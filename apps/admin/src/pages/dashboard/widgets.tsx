import {
  ActionIcon,
  Anchor,
  Box,
  Card,
  Group,
  Progress,
  SegmentedControl,
  SimpleGrid,
  Stack,
  Table,
  Text,
  ThemeIcon,
  Title,
  Tooltip,
  UnstyledButton,
} from '@mantine/core';
import { BarChart, DonutChart } from '@mantine/charts';
import { useLocalStorage } from '@mantine/hooks';
import {
  IconAlertTriangle,
  IconChartBar,
  IconChartDonut,
  IconCircleCheck,
  IconCircleDashed,
  IconClipboardCheck,
  IconRocket,
  IconX,
} from '@tabler/icons-react';
import dayjs from 'dayjs';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Link } from 'react-router';
import type { AdminBookingPage, BookingSummary, OperationsReport } from '../../api/types';
import { AttentionBadge, EmptyState, ErrorCard, LoadingSkeleton, SectionCard } from '../../components/ui';
import { formatDateTime, formatMoney } from '../../lib/format';
import { bookingStatus, bookingStatusOrder } from '../../theme/status';
import classes from './Dashboard.module.css';

/** Today's bookings by status: a donut with the counts listed beside it (the list is the text version). */
export function StatusMix({ summary }: { summary: BookingSummary | undefined }) {
  const { t } = useTranslation();
  const data = bookingStatusOrder
    .map((status) => ({ status, value: summary?.byStatus[status] ?? 0 }))
    .filter((d) => d.value > 0)
    .map((d) => ({
      name: t(bookingStatus[d.status].labelKey),
      value: d.value,
      color: `${bookingStatus[d.status].color}.6`,
    }));

  return (
    <SectionCard title={t('dashboard.statusMix')} icon={<IconChartDonut size={18} />}>
      {!summary ? (
        <LoadingSkeleton />
      ) : summary.total === 0 ? (
        <EmptyState compact icon={<IconChartDonut size={20} />} title={t('dashboard.statusEmpty')} />
      ) : (
        <Group wrap="nowrap" gap="lg" align="center">
          <Box pos="relative" style={{ flex: 'none' }}>
            <DonutChart data={data} size={132} thickness={18} withTooltip={false} paddingAngle={data.length > 1 ? 2 : 0} strokeWidth={0} aria-hidden />
            <Stack gap={0} align="center" pos="absolute" inset={0} justify="center" aria-hidden>
              <Text fz={24} fw={700} lh={1} className="tabular">
                {summary.total}
              </Text>
              <Text size="xs" c="dimmed">
                {t('dashboard.total')}
              </Text>
            </Stack>
          </Box>
          <Stack gap={6} style={{ flex: 1, minWidth: 0 }} component="ul" m={0} p={0}>
            {data.map((d) => (
              <Group key={d.name} component="li" justify="space-between" wrap="nowrap" gap="xs" style={{ listStyle: 'none' }}>
                <Group gap={8} wrap="nowrap" style={{ minWidth: 0 }}>
                  <span
                    className={classes.legendDot}
                    style={{
                      background: `var(--mantine-color-${d.color.replace('.', '-')})`,
                    }}
                  />
                  <Text size="sm" truncate>
                    {d.name}
                  </Text>
                </Group>
                <Text size="sm" fw={600} className="tabular">
                  {d.value}
                </Text>
              </Group>
            ))}
          </Stack>
        </Group>
      )}
    </SectionCard>
  );
}

const rowStyle = { borderRadius: 'var(--mantine-radius-md)', display: 'block' };

/** Upcoming bookings flagged for an admin, and today's finished shifts still without attendance. */
export function NeedsAttentionList({ page, missingShifts }: { page: AdminBookingPage | undefined; missingShifts: number }) {
  const { t } = useTranslation();
  const items = page?.items ?? [];
  const clear = page && items.length === 0 && missingShifts === 0;

  return (
    <SectionCard
      title={t('attention.title')}
      icon={<IconAlertTriangle size={18} />}
      actions={
        (page?.total ?? 0) > items.length && (
          <Anchor component={Link} to="/bookings?needsAttention=true" size="sm">
            {t('attention.viewAll')}
          </Anchor>
        )
      }
    >
      {!page ? (
        <LoadingSkeleton />
      ) : clear ? (
        <EmptyState compact icon={<IconCircleCheck size={20} />} title={t('attention.empty')} />
      ) : (
        <Stack gap={4}>
          {items.map((b) => (
            <UnstyledButton key={b.id} component={Link} to={`/bookings/${b.id}`} p={8} className="hoverable" style={rowStyle}>
              <Group justify="space-between" wrap="nowrap">
                <div style={{ minWidth: 0 }}>
                  <Text size="sm" fw={600} ff="var(--app-mono)">
                    {b.reference}
                  </Text>
                  <Text size="xs" c="dimmed" truncate>
                    {formatDateTime(b.startsAt)} · {b.serviceArea}
                  </Text>
                </div>
                <AttentionBadge reason={b.attentionReason} size="sm" />
              </Group>
            </UnstyledButton>
          ))}
          {missingShifts > 0 && (
            <UnstyledButton component={Link} to="/attendance" p={8} className="hoverable" style={rowStyle}>
              <Group gap="sm" wrap="nowrap">
                <ThemeIcon size={28} variant="light" color="orange" radius="md">
                  <IconClipboardCheck size={16} />
                </ThemeIcon>
                <Text size="sm" fw={500}>
                  {t('attention.attendanceMissing', { count: missingShifts })}
                </Text>
              </Group>
            </UnstyledButton>
          )}
        </Stack>
      )}
    </SectionCard>
  );
}

/** Bookings per day for the last 7 days (completed / open / cancelled or unavailable), as a chart or a table. */
export function LastSevenDays({
  report,
  isError,
  onRetry,
}: {
  report: OperationsReport | undefined;
  isError: boolean;
  onRetry: () => void;
}) {
  const { t, i18n } = useTranslation();
  const [view, setView] = useState<'chart' | 'table'>('chart');
  const rtl = i18n.dir() === 'rtl';
  const days = (report?.byDay ?? []).map((d) => ({
    day: dayjs(d.key).format('ddd D'),
    completed: d.completed,
    open: d.open,
    notDone: d.cancelled + d.customerUnavailable,
    revenue: d.revenue,
    collected: d.collected,
  }));
  const series = [
    {
      name: 'completed',
      label: t('dashboard.seriesCompleted'),
      color: 'green.6',
    },
    { name: 'open', label: t('dashboard.seriesOpen'), color: 'blue.6' },
    { name: 'notDone', label: t('dashboard.seriesNotDone'), color: 'gray.5' },
  ];

  return (
    <SectionCard
      title={t('dashboard.week')}
      icon={<IconChartBar size={18} />}
      actions={
        <>
          <Anchor component={Link} to="/reports" size="sm">
            {t('dashboard.openReports')}
          </Anchor>
          <SegmentedControl
            size="xs"
            value={view}
            onChange={(v) => setView(v as 'chart' | 'table')}
            data={[
              { value: 'chart', label: t('dashboard.viewChart') },
              { value: 'table', label: t('dashboard.viewTable') },
            ]}
            aria-label={t('dashboard.week')}
          />
        </>
      }
    >
      {isError ? (
        <ErrorCard onRetry={onRetry} />
      ) : !report ? (
        <LoadingSkeleton />
      ) : (
        <>
          <SimpleGrid cols={{ base: 2, sm: 4 }} mb="md" spacing="sm">
            <Figure label={t('dashboard.weekBookings')} value={String(report.totals.bookings)} />
            <Figure label={t('dashboard.weekRevenue')} value={formatMoney(report.totals.revenue)} />
            <Figure label={t('dashboard.weekCollected')} value={formatMoney(report.totals.collected)} />
            <Figure label={t('dashboard.weekCompletion')} value={`${report.totals.completionRate}%`} />
          </SimpleGrid>
          {view === 'chart' ? (
            <BarChart
              h={240}
              data={days}
              dataKey="day"
              type="stacked"
              series={series}
              withLegend
              legendProps={{ verticalAlign: 'bottom' }}
              tickLine="none"
              gridAxis="y"
              barProps={{ radius: 2 }}
              maxBarWidth={36}
              xAxisProps={{ reversed: rtl }}
              yAxisProps={{
                orientation: rtl ? 'right' : 'left',
                allowDecimals: false,
                width: 32,
              }}
              aria-label={t('dashboard.week')}
            />
          ) : (
            <Table.ScrollContainer minWidth={480}>
              <Table>
                <Table.Thead>
                  <Table.Tr>
                    <Table.Th>{t('dashboard.day')}</Table.Th>
                    {series.map((s) => (
                      <Table.Th key={s.name} ta="end">
                        {s.label}
                      </Table.Th>
                    ))}
                    <Table.Th ta="end">{t('dashboard.weekRevenue')}</Table.Th>
                    <Table.Th ta="end">{t('dashboard.weekCollected')}</Table.Th>
                  </Table.Tr>
                </Table.Thead>
                <Table.Tbody>
                  {days.map((d) => (
                    <Table.Tr key={d.day}>
                      <Table.Td>{d.day}</Table.Td>
                      <Table.Td ta="end">{d.completed}</Table.Td>
                      <Table.Td ta="end">{d.open}</Table.Td>
                      <Table.Td ta="end">{d.notDone}</Table.Td>
                      <Table.Td ta="end">{formatMoney(d.revenue)}</Table.Td>
                      <Table.Td ta="end">{formatMoney(d.collected)}</Table.Td>
                    </Table.Tr>
                  ))}
                </Table.Tbody>
              </Table>
            </Table.ScrollContainer>
          )}
        </>
      )}
    </SectionCard>
  );
}

function Figure({ label, value }: { label: string; value: string }) {
  return (
    <Stack
      gap={0}
      p="xs"
      style={{
        background: 'var(--app-surface-muted)',
        borderRadius: 'var(--mantine-radius-md)',
      }}
    >
      <Text size="xs" c="dimmed">
        {label}
      </Text>
      <Text fw={700} className="tabular">
        {value}
      </Text>
    </Stack>
  );
}

export interface SetupItem {
  done: boolean;
  label: string;
  to: string;
}

/** What still has to be set up before customers can book. Hidden once everything is done, or when dismissed. */
export function SetupChecklist({ items, loaded }: { items: SetupItem[]; loaded: boolean }) {
  const { t } = useTranslation();
  const [dismissed, setDismissed] = useLocalStorage({
    key: 'admin.setupDismissed',
    defaultValue: false,
  });
  const done = items.filter((i) => i.done).length;
  if (!loaded || dismissed || done === items.length) return null;

  return (
    <Card mb="lg" style={{ borderColor: 'var(--mantine-primary-color-light-color)' }}>
      <Group justify="space-between" align="flex-start" wrap="nowrap" mb="sm">
        <Group gap="sm" wrap="nowrap">
          <ThemeIcon size={36} radius="md" variant="light">
            <IconRocket size={20} />
          </ThemeIcon>
          <div>
            <Title order={4}>{t('dashboard.setup')}</Title>
            <Text size="sm" c="dimmed">
              {t('dashboard.setupHint')}
            </Text>
          </div>
        </Group>
        <Group gap="sm" wrap="nowrap">
          <Text size="sm" fw={600} className="tabular">
            {t('dashboard.setupProgress', { done, total: items.length })}
          </Text>
          <Tooltip label={t('dashboard.setupDismiss')}>
            <ActionIcon variant="subtle" color="gray" onClick={() => setDismissed(true)} aria-label={t('dashboard.setupDismiss')}>
              <IconX size={18} />
            </ActionIcon>
          </Tooltip>
        </Group>
      </Group>
      <Progress
        value={(done / items.length) * 100}
        size="sm"
        mb="md"
        aria-label={t('dashboard.setupProgress', { done, total: items.length })}
      />
      <SimpleGrid cols={{ base: 1, sm: 2, lg: 4 }} spacing="sm">
        {items.map((item) => (
          <Group key={item.to} gap="xs" wrap="nowrap" align="flex-start">
            <ThemeIcon color={item.done ? 'green' : 'gray'} variant="light" radius="xl" size={22} style={{ flex: 'none' }}>
              {item.done ? <IconCircleCheck size={15} /> : <IconCircleDashed size={15} />}
            </ThemeIcon>
            <Anchor
              component={Link}
              to={item.to}
              size="sm"
              c={item.done ? 'dimmed' : undefined}
              td={item.done ? 'line-through' : undefined}
            >
              {item.label}
            </Anchor>
          </Group>
        ))}
      </SimpleGrid>
    </Card>
  );
}
