import { Button, Card, Chip, Group, Menu, Progress, SegmentedControl, SimpleGrid, Stack, Tabs, Text } from '@mantine/core';
import { BarChart } from '@mantine/charts';
import { DatePickerInput } from '@mantine/dates';
import {
  IconCalendarStats,
  IconCash,
  IconChartBar,
  IconChevronDown,
  IconCircleCheck,
  IconCircleX,
  IconDownload,
  IconMap2,
  IconPackage,
  IconStar,
  IconUsers,
} from '@tabler/icons-react';
import { useQuery } from '@tanstack/react-query';
import dayjs from 'dayjs';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { api, download, query } from '../api/client';
import type { OperationsReport, ReportLine } from '../api/types';
import { DataTable, EmptyState, ErrorCard, LoadingSkeleton, Money, PageHeader, SectionCard, StatCard, type Column } from '../components/ui';
import { notifyError } from '../lib/feedback';
import { businessToday, formatDate, formatMoney } from '../lib/format';

/** One row per day / employee / area / package; the name cell shows a bar of its share of revenue. */
function LinesTable({
  lines,
  nameLabel,
  formatName,
  share = true,
}: {
  lines: ReportLine[];
  nameLabel: string;
  formatName?: (line: ReportLine) => string;
  share?: boolean;
}) {
  const { t } = useTranslation();
  const shown = lines.filter((l) => l.bookings > 0);
  const maxRevenue = Math.max(...shown.map((l) => l.revenue), 0);
  const columns: Column<ReportLine>[] = [
    {
      key: 'name',
      header: nameLabel,
      width: '26%',
      render: (l) => (
        <Stack gap={4}>
          <Text size="sm" fw={500}>
            {formatName ? formatName(l) : l.name}
          </Text>
          {share && maxRevenue > 0 && <Progress value={(l.revenue / maxRevenue) * 100} size={4} aria-hidden />}
        </Stack>
      ),
    },
    { key: 'bookings', header: t('reports.bookings'), align: 'end', render: (l) => l.bookings },
    {
      key: 'completed',
      header: t('reports.completed'),
      align: 'end',
      nowrap: true,
      render: (l) => (
        <>
          {l.completed}{' '}
          <Text span c="dimmed" size="xs">
            ({l.completionRate}%)
          </Text>
        </>
      ),
    },
    { key: 'cancelled', header: t('reports.cancelled'), align: 'end', render: (l) => l.cancelled },
    { key: 'noShow', header: t('reports.noShow'), align: 'end', render: (l) => l.customerUnavailable },
    { key: 'revenue', header: t('reports.revenue'), align: 'end', render: (l) => <Money value={l.revenue} fw={600} size="sm" /> },
    { key: 'discounts', header: t('reports.discounts'), align: 'end', render: (l) => <Money value={l.discounts} size="sm" /> },
    { key: 'collected', header: t('reports.collected'), align: 'end', render: (l) => <Money value={l.collected} size="sm" /> },
    {
      key: 'rating',
      header: t('reports.averageRating'),
      align: 'end',
      nowrap: true,
      render: (l) =>
        l.averageRating != null ? (
          <Group gap={4} justify="flex-end" wrap="nowrap">
            <IconStar size={14} fill="var(--app-gold)" color="var(--app-gold)" aria-hidden />
            <Text size="sm">
              {l.averageRating.toFixed(1)}{' '}
              <Text span c="dimmed" size="xs">
                ({l.ratings})
              </Text>
            </Text>
          </Group>
        ) : (
          '—'
        ),
    },
  ];
  return (
    <DataTable
      bare
      columns={columns}
      rows={shown}
      rowKey={(l) => l.key}
      minWidth={900}
      empty={<EmptyState compact icon={<IconChartBar size={20} />} title={t('reports.noData')} />}
    />
  );
}

/** The CSV exports of the chosen dates, in one menu. */
function ExportMenu({ dates, suffix }: { dates: string; suffix: string }) {
  const { t } = useTranslation();
  const [busy, setBusy] = useState(false);
  const files = [
    { label: t('reports.exportReport'), path: `/admin/reports/operations/export${dates}`, name: `operations-${suffix}` },
    { label: t('reports.exportBookings'), path: `/admin/bookings/export${dates}`, name: `bookings-${suffix}` },
    { label: t('reports.exportCash'), path: `/admin/payments/cash/export${dates}`, name: `cash-${suffix}` },
    { label: t('reports.exportAttendance'), path: `/admin/attendance/export${dates}`, name: `attendance-${suffix}` },
  ];
  return (
    <Menu position="bottom-end">
      <Menu.Target>
        <Button variant="default" leftSection={<IconDownload size={16} />} rightSection={<IconChevronDown size={14} />} loading={busy}>
          {t('reports.exports')}
        </Button>
      </Menu.Target>
      <Menu.Dropdown>
        {files.map((f) => (
          <Menu.Item
            key={f.name}
            leftSection={<IconDownload size={14} />}
            onClick={() => {
              setBusy(true);
              download(f.path, f.name)
                .catch(notifyError)
                .finally(() => setBusy(false));
            }}
          >
            {f.label}
          </Menu.Item>
        ))}
      </Menu.Dropdown>
    </Menu>
  );
}

/** Operations report for a date range, plus CSV exports of bookings, cash and attendance. */
export function ReportsPage() {
  const { t, i18n } = useTranslation();
  const today = businessToday();
  const [range, setRange] = useState<[string | null, string | null]>([dayjs(today).subtract(6, 'day').format('YYYY-MM-DD'), today]);
  const [chartView, setChartView] = useState<'money' | 'bookings'>('money');
  const from = range[0] ?? today;
  const to = range[1] ?? from;
  const dates = query({ from, to });
  const report = useQuery({
    queryKey: ['/admin/reports/operations', dates],
    queryFn: () => api.get<OperationsReport>(`/admin/reports/operations${dates}`),
  });
  const suffix = `${from}-${to}.csv`;
  const rtl = i18n.dir() === 'rtl';

  const presets = [
    { value: '7', label: t('reports.last7'), from: dayjs(today).subtract(6, 'day').format('YYYY-MM-DD'), to: today },
    { value: '30', label: t('reports.last30'), from: dayjs(today).subtract(29, 'day').format('YYYY-MM-DD'), to: today },
    { value: 'month', label: t('reports.thisMonth'), from: dayjs(today).startOf('month').format('YYYY-MM-DD'), to: today },
    {
      value: 'lastMonth',
      label: t('reports.lastMonth'),
      from: dayjs(today).subtract(1, 'month').startOf('month').format('YYYY-MM-DD'),
      to: dayjs(today).subtract(1, 'month').endOf('month').format('YYYY-MM-DD'),
    },
  ];
  const preset = presets.find((p) => p.from === from && p.to === to)?.value ?? null;

  const r = report.data;
  const trend = (pick: (l: ReportLine) => number) => (r && r.byDay.length > 1 ? r.byDay.map(pick) : undefined);
  const days = (r?.byDay ?? []).map((d) => ({
    day: dayjs(d.key).format(r && r.byDay.length > 14 ? 'D/M' : 'ddd D'),
    revenue: d.revenue,
    collected: d.collected,
    completed: d.completed,
    open: d.open,
    notDone: d.cancelled + d.customerUnavailable,
  }));

  return (
    <>
      <PageHeader title={t('reports.title')} subtitle={r ? `${formatDate(r.from)} – ${formatDate(r.to)}` : undefined}>
        <ExportMenu dates={dates} suffix={suffix} />
      </PageHeader>

      <Card padding="sm" mb="md">
        <Group gap="md" align="center" wrap="wrap">
          <Chip.Group
            multiple={false}
            value={preset}
            onChange={(v) => {
              const p = presets.find((x) => x.value === v);
              if (p) setRange([p.from, p.to]);
            }}
          >
            <Group gap={6}>
              {presets.map((p) => (
                <Chip key={p.value} value={p.value} size="sm" variant="light">
                  {p.label}
                </Chip>
              ))}
            </Group>
          </Chip.Group>
          <DatePickerInput
            type="range"
          valueFormat="D MMM YYYY"
            aria-label={t('reports.dates')}
            value={range}
            onChange={setRange}
            allowSingleDateInRange
            maxDate={dayjs(from).add(92, 'day').format('YYYY-MM-DD')}
            w={260}
          />
          <Text size="xs" c="dimmed">
            {t('reports.rangeHint')}
          </Text>
        </Group>
      </Card>

      {report.isError ? (
        <ErrorCard message={report.error.message} onRetry={() => void report.refetch()} />
      ) : !r ? (
        <LoadingSkeleton kind="cards" />
      ) : (
        <Stack gap="md">
          <SimpleGrid cols={{ base: 1, xs: 2, md: 3, xl: 6 }} spacing="md">
            <StatCard
              label={t('reports.bookings')}
              value={r.totals.bookings}
              icon={<IconCalendarStats size={20} />}
              hint={`${t('reports.open')}: ${r.totals.open}`}
              sparkline={trend((l) => l.bookings)}
            />
            <StatCard
              label={t('reports.completed')}
              value={r.totals.completed}
              icon={<IconCircleCheck size={20} />}
              color="green"
              hint={`${t('reports.completion')}: ${r.totals.completionRate}%`}
              sparkline={trend((l) => l.completed)}
            />
            <StatCard
              label={t('reports.cancelled')}
              value={r.totals.cancelled}
              icon={<IconCircleX size={20} />}
              color="gray"
              hint={`${t('reports.noShow')}: ${r.totals.customerUnavailable}`}
            />
            <StatCard
              label={t('reports.revenue')}
              value={formatMoney(r.totals.revenue)}
              icon={<IconChartBar size={20} />}
              color="indigo"
              hint={t('reports.revenueHint')}
              sparkline={trend((l) => l.revenue)}
            />
            <StatCard
              label={t('reports.collected')}
              value={formatMoney(r.totals.collected)}
              icon={<IconCash size={20} />}
              color="green"
              hint={`${t('reports.discounts')}: ${formatMoney(r.totals.discounts)}`}
              sparkline={trend((l) => l.collected)}
            />
            <StatCard
              label={t('reports.averageRating')}
              value={r.totals.averageRating != null ? r.totals.averageRating.toFixed(2) : '—'}
              icon={<IconStar size={20} />}
              color="gold"
              hint={`${t('reports.ratings')}: ${r.totals.ratings}`}
            />
          </SimpleGrid>

          {r.byDay.length > 1 && (
            <SectionCard
              title={t('reports.perDay')}
              icon={<IconChartBar size={18} />}
              actions={
                <SegmentedControl
                  size="xs"
                  value={chartView}
                  onChange={(v) => setChartView(v as 'money' | 'bookings')}
                  data={[
                    { value: 'money', label: t('reports.money') },
                    { value: 'bookings', label: t('reports.bookings') },
                  ]}
                  aria-label={t('reports.perDay')}
                />
              }
            >
              <Text size="xs" c="dimmed" mb="sm">
                {t('reports.perDayHint')}
              </Text>
              <BarChart
                h={260}
                data={days}
                dataKey="day"
                type={chartView === 'money' ? 'default' : 'stacked'}
                series={
                  chartView === 'money'
                    ? [
                        { name: 'revenue', label: t('reports.revenue'), color: 'indigo.6' },
                        { name: 'collected', label: t('reports.collected'), color: 'green.6' },
                      ]
                    : [
                        { name: 'completed', label: t('dashboard.seriesCompleted'), color: 'green.6' },
                        { name: 'open', label: t('dashboard.seriesOpen'), color: 'blue.6' },
                        { name: 'notDone', label: t('dashboard.seriesNotDone'), color: 'gray.5' },
                      ]
                }
                withLegend
                legendProps={{ verticalAlign: 'bottom' }}
                tickLine="none"
                gridAxis="y"
                barProps={{ radius: 2 }}
                maxBarWidth={28}
                valueFormatter={chartView === 'money' ? (v) => formatMoney(v) : undefined}
                xAxisProps={{ reversed: rtl }}
                yAxisProps={{ orientation: rtl ? 'right' : 'left', width: 48, allowDecimals: chartView === 'money' }}
                aria-label={t('reports.perDay')}
              />
            </SectionCard>
          )}

          <Card padding={0}>
            <Tabs defaultValue="day" variant="pills" radius="md">
              <Tabs.List p="sm" style={{ borderBottom: '1px solid var(--app-border)' }}>
                <Tabs.Tab value="day" leftSection={<IconCalendarStats size={16} />}>
                  {t('reports.byDay')}
                </Tabs.Tab>
                <Tabs.Tab value="employee" leftSection={<IconUsers size={16} />}>
                  {t('reports.byEmployee')}
                </Tabs.Tab>
                <Tabs.Tab value="area" leftSection={<IconMap2 size={16} />}>
                  {t('reports.byArea')}
                </Tabs.Tab>
                <Tabs.Tab value="package" leftSection={<IconPackage size={16} />}>
                  {t('reports.byPackage')}
                </Tabs.Tab>
              </Tabs.List>
              <Tabs.Panel value="day">
                <LinesTable lines={r.byDay} nameLabel={t('common.date')} formatName={(l) => formatDate(l.key)} />
              </Tabs.Panel>
              <Tabs.Panel value="employee">
                <LinesTable lines={r.byEmployee} nameLabel={t('bookings.employee')} />
              </Tabs.Panel>
              <Tabs.Panel value="area">
                <LinesTable lines={r.byArea} nameLabel={t('nav.coverage')} />
              </Tabs.Panel>
              <Tabs.Panel value="package">
                <LinesTable lines={r.byPackage} nameLabel={t('nav.packages')} />
              </Tabs.Panel>
            </Tabs>
          </Card>
        </Stack>
      )}
    </>
  );
}
