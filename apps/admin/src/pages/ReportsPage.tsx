import { Card, Group, SimpleGrid, Stack, Table, Tabs, Text, Title } from '@mantine/core';
import { DatePickerInput } from '@mantine/dates';
import { useQuery } from '@tanstack/react-query';
import dayjs from 'dayjs';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { api, query } from '../api/client';
import type { OperationsReport, ReportLine } from '../api/types';
import { PageHeader, QueryState } from '../components/common';
import { DownloadButton } from '../components/downloads';
import { businessToday, formatDate, formatMoney } from '../lib/format';

function Kpi({ label, value, hint }: { label: string; value: string | number; hint?: string }) {
  return (
    <Card withBorder padding="sm">
      <Text size="xs" c="dimmed">
        {label}
      </Text>
      <Text fw={700} fz={24}>
        {value}
      </Text>
      {hint && (
        <Text size="xs" c="dimmed">
          {hint}
        </Text>
      )}
    </Card>
  );
}

function LinesTable({ lines, nameLabel, formatName }: { lines: ReportLine[]; nameLabel: string; formatName?: (line: ReportLine) => string }) {
  const { t } = useTranslation();
  const shown = lines.filter((l) => l.bookings > 0);
  if (shown.length === 0) {
    return <Text c="dimmed">{t('common.empty')}</Text>;
  }
  return (
    <Table.ScrollContainer minWidth={800}>
      <Table striped highlightOnHover>
        <Table.Thead>
          <Table.Tr>
            <Table.Th>{nameLabel}</Table.Th>
            <Table.Th>{t('reports.bookings')}</Table.Th>
            <Table.Th>{t('reports.completed')}</Table.Th>
            <Table.Th>{t('reports.cancelled')}</Table.Th>
            <Table.Th>{t('reports.noShow')}</Table.Th>
            <Table.Th>{t('reports.revenue')}</Table.Th>
            <Table.Th>{t('reports.discounts')}</Table.Th>
            <Table.Th>{t('reports.collected')}</Table.Th>
            <Table.Th>{t('reports.averageRating')}</Table.Th>
          </Table.Tr>
        </Table.Thead>
        <Table.Tbody>
          {shown.map((l) => (
            <Table.Tr key={l.key}>
              <Table.Td>{formatName ? formatName(l) : l.name}</Table.Td>
              <Table.Td>{l.bookings}</Table.Td>
              <Table.Td>
                {l.completed} <Text span c="dimmed" size="xs">({l.completionRate}%)</Text>
              </Table.Td>
              <Table.Td>{l.cancelled}</Table.Td>
              <Table.Td>{l.customerUnavailable}</Table.Td>
              <Table.Td>{formatMoney(l.revenue)}</Table.Td>
              <Table.Td>{formatMoney(l.discounts)}</Table.Td>
              <Table.Td>{formatMoney(l.collected)}</Table.Td>
              <Table.Td>{l.averageRating != null ? `${l.averageRating.toFixed(1)} ★ (${l.ratings})` : '—'}</Table.Td>
            </Table.Tr>
          ))}
        </Table.Tbody>
      </Table>
    </Table.ScrollContainer>
  );
}

/** Operations report for a date range, plus CSV exports of bookings, cash and attendance. */
export function ReportsPage() {
  const { t } = useTranslation();
  const today = businessToday();
  const [range, setRange] = useState<[string | null, string | null]>([dayjs(today).subtract(6, 'day').format('YYYY-MM-DD'), today]);
  const from = range[0] ?? today;
  const to = range[1] ?? from;
  const dates = query({ from, to });
  const report = useQuery({
    queryKey: ['/admin/reports/operations', dates],
    queryFn: () => api.get<OperationsReport>(`/admin/reports/operations${dates}`),
  });
  const suffix = `${from}-${to}.csv`;

  return (
    <>
      <PageHeader title={t('reports.title')} />
      <Group align="flex-end" mb="md" justify="space-between">
        <DatePickerInput
          type="range"
          label={t('reports.dates')}
          description={t('reports.rangeHint')}
          value={range}
          onChange={setRange}
          allowSingleDateInRange
          maxDate={dayjs(from).add(92, 'day').format('YYYY-MM-DD')}
          w={340}
        />
        <Stack gap={4}>
          <Text size="sm" fw={500}>
            {t('reports.exports')}
          </Text>
          <Group gap="xs">
            <DownloadButton path={`/admin/reports/operations/export${dates}`} fileName={`operations-${suffix}`} label={t('reports.exportReport')} />
            <DownloadButton path={`/admin/bookings/export${dates}`} fileName={`bookings-${suffix}`} label={t('reports.exportBookings')} />
            <DownloadButton path={`/admin/payments/cash/export${dates}`} fileName={`cash-${suffix}`} label={t('reports.exportCash')} />
            <DownloadButton path={`/admin/attendance/export${dates}`} fileName={`attendance-${suffix}`} label={t('reports.exportAttendance')} />
          </Group>
        </Stack>
      </Group>

      <QueryState query={report}>
        {(r) => (
          <Stack>
            <SimpleGrid cols={{ base: 2, sm: 3, lg: 6 }}>
              <Kpi label={t('reports.bookings')} value={r.totals.bookings} hint={`${t('reports.open')}: ${r.totals.open}`} />
              <Kpi label={t('reports.completed')} value={r.totals.completed} hint={`${t('reports.completion')}: ${r.totals.completionRate}%`} />
              <Kpi
                label={t('reports.cancelled')}
                value={r.totals.cancelled}
                hint={`${t('reports.noShow')}: ${r.totals.customerUnavailable}`}
              />
              <Kpi label={t('reports.revenue')} value={formatMoney(r.totals.revenue)} hint={t('reports.revenueHint')} />
              <Kpi
                label={t('reports.collected')}
                value={formatMoney(r.totals.collected)}
                hint={`${t('reports.discounts')}: ${formatMoney(r.totals.discounts)}`}
              />
              <Kpi
                label={t('reports.averageRating')}
                value={r.totals.averageRating != null ? `${r.totals.averageRating.toFixed(2)} ★` : '—'}
                hint={`${t('reports.ratings')}: ${r.totals.ratings}`}
              />
            </SimpleGrid>

            <Card withBorder>
              <Tabs defaultValue="day">
                <Tabs.List mb="sm">
                  <Tabs.Tab value="day">{t('reports.byDay')}</Tabs.Tab>
                  <Tabs.Tab value="employee">{t('reports.byEmployee')}</Tabs.Tab>
                  <Tabs.Tab value="area">{t('reports.byArea')}</Tabs.Tab>
                  <Tabs.Tab value="package">{t('reports.byPackage')}</Tabs.Tab>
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
            <Title order={6} c="dimmed" fw={400}>
              {formatDate(r.from)} – {formatDate(r.to)}
            </Title>
          </Stack>
        )}
      </QueryState>
    </>
  );
}
