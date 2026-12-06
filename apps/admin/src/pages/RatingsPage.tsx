import { Anchor, Grid, Group, Progress, Rating as Stars, Select, Stack, Text } from '@mantine/core';
import { DatePickerInput } from '@mantine/dates';
import { IconMessageCircle, IconStar, IconStarOff } from '@tabler/icons-react';
import { useQuery } from '@tanstack/react-query';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Link } from 'react-router';
import { api, query } from '../api/client';
import type { Employee, RatingItem, RatingPage } from '../api/types';
import {
  DataTable,
  EmptyState,
  EntityLink,
  ErrorCard,
  FilterBar,
  LoadingSkeleton,
  PageHeader,
  SectionCard,
  type ActiveFilter,
  type Column,
} from '../components/ui';
import { formatDate, formatDateTime } from '../lib/format';

const pageSize = 50;
const scoreColor = (score: number) => (score <= 2 ? 'red' : score === 3 ? 'yellow' : 'green');

/** Post-service ratings: average and spread for the filter, and each rating with its comment. */
export function RatingsPage() {
  const { t } = useTranslation();
  const [range, setRange] = useState<[string | null, string | null]>([null, null]);
  const [employeeId, setEmployeeId] = useState<string | null>(null);
  const [maxScore, setMaxScore] = useState<string | null>(null);
  const [page, setPage] = useState(1);

  const employees = useQuery({ queryKey: ['/admin/employees'], queryFn: () => api.get<Employee[]>('/admin/employees') });
  const url = `/admin/ratings${query({ from: range[0], to: range[1] ?? range[0], employeeId, maxScore, page, pageSize })}`;
  const ratings = useQuery({ queryKey: ['/admin/ratings', url], queryFn: () => api.get<RatingPage>(url) });

  const reset =
    <T,>(set: (v: T) => void) =>
    (v: T) => {
      set(v);
      setPage(1);
    };

  const scoreOptions = [
    { value: '2', label: t('ratings.lowOnly') },
    { value: '3', label: `${t('ratings.maxScore')} 3` },
    { value: '4', label: `${t('ratings.maxScore')} 4` },
  ];
  const active: ActiveFilter[] = [
    ...(range[0]
      ? [
          {
            key: 'dates',
            label: range[1] && range[1] !== range[0] ? `${formatDate(range[0])} – ${formatDate(range[1])}` : formatDate(range[0]),
            onRemove: () => reset(setRange)([null, null]),
          },
        ]
      : []),
    ...(employeeId
      ? [
          {
            key: 'employee',
            label: employees.data?.find((e) => e.id === employeeId)?.fullName ?? '…',
            onRemove: () => reset(setEmployeeId)(null),
          },
        ]
      : []),
    ...(maxScore
      ? [
          {
            key: 'score',
            label: scoreOptions.find((o) => o.value === maxScore)?.label ?? maxScore,
            onRemove: () => reset(setMaxScore)(null),
          },
        ]
      : []),
  ];

  const columns: Column<RatingItem>[] = [
    {
      key: 'score',
      header: t('ratings.score'),
      nowrap: true,
      render: (r) => (
        <Group gap={6} wrap="nowrap">
          <Stars value={r.score} readOnly size="sm" aria-hidden color={scoreColor(r.score)} />
          <Text size="sm" fw={600} className="tabular">
            {r.score}/5
          </Text>
        </Group>
      ),
    },
    {
      key: 'comment',
      header: t('ratings.comment'),
      render: (r) =>
        r.comment ? (
          <Text size="sm" maw={420} style={{ whiteSpace: 'pre-line' }}>
            {r.comment}
          </Text>
        ) : (
          <Text size="sm" c="dimmed">
            —
          </Text>
        ),
    },
    {
      key: 'ref',
      header: t('bookings.reference'),
      nowrap: true,
      render: (r) => (
        <Anchor component={Link} to={`/bookings/${r.bookingId}`} ff="var(--app-mono)" size="sm" fw={600}>
          {r.reference}
        </Anchor>
      ),
    },
    {
      key: 'customer',
      header: t('bookings.customer'),
      render: (r) => <EntityLink to={`/customers/${r.customer.id}`} name={r.customer.name ?? '—'} sub={r.customer.mobile} />,
    },
    {
      key: 'employee',
      header: t('bookings.employee'),
      render: (r) =>
        r.employee ? (
          <EntityLink to={`/employees/${r.employee.id}`} name={r.employee.name} sub={r.employee.code} color="indigo" />
        ) : (
          '—'
        ),
    },
    { key: 'at', header: t('common.date'), nowrap: true, render: (r) => formatDateTime(r.createdAt) },
  ];

  const summary = ratings.data?.summary;

  return (
    <>
      <PageHeader title={t('navEngagement.ratings')} subtitle={t('ratings.subtitle')} />
      <FilterBar
        active={active}
        onClearAll={() => {
          setRange([null, null]);
          setEmployeeId(null);
          setMaxScore(null);
          setPage(1);
        }}
      >
        <DatePickerInput
          type="range"
          valueFormat="D MMM YYYY"
          aria-label={t('bookings.dates')}
          placeholder={t('bookings.dates')}
          value={range}
          onChange={reset(setRange)}
          allowSingleDateInRange
          clearable
          w={240}
        />
        <Select
          aria-label={t('bookings.employee')}
          data={(employees.data ?? []).map((e) => ({ value: e.id, label: `${e.fullName} (${e.employeeCode})` }))}
          value={employeeId}
          onChange={reset(setEmployeeId)}
          clearable
          searchable
          placeholder={`${t('bookings.employee')}: ${t('common.all')}`}
          w={220}
        />
        <Select
          aria-label={t('ratings.score')}
          data={scoreOptions}
          value={maxScore}
          onChange={reset(setMaxScore)}
          clearable
          placeholder={`${t('ratings.score')}: ${t('common.all')}`}
          w={170}
        />
      </FilterBar>

      {ratings.isError ? (
        <ErrorCard message={ratings.error.message} onRetry={() => void ratings.refetch()} />
      ) : (
        <>
          {!summary ? (
            <LoadingSkeleton kind="cards" />
          ) : (
            <Grid gap="md" mb="md">
              <Grid.Col span={{ base: 12, md: 4 }}>
                <SectionCard title={t('ratings.average')} icon={<IconStar size={18} />} h="100%">
                  <Stack gap={4} align="flex-start">
                    <Group gap="sm" align="baseline">
                      <Text fz={44} fw={700} lh={1} className="tabular">
                        {summary.average?.toFixed(2) ?? '—'}
                      </Text>
                      <Text c="dimmed">/ 5</Text>
                    </Group>
                    <Stars value={summary.average ?? 0} fractions={4} readOnly size="lg" aria-hidden />
                    <Text size="sm" c="dimmed" mt={4}>
                      {t('ratings.basedOn', { count: summary.count })}
                    </Text>
                  </Stack>
                </SectionCard>
              </Grid.Col>
              <Grid.Col span={{ base: 12, md: 8 }}>
                <SectionCard title={t('ratings.distribution')} icon={<IconMessageCircle size={18} />} h="100%">
                  <Stack gap={10}>
                    {[5, 4, 3, 2, 1].map((score) => {
                      const count = summary.distribution[score - 1] ?? 0;
                      const share = summary.count ? (count / summary.count) * 100 : 0;
                      return (
                        <Group key={score} gap="sm" wrap="nowrap">
                          <Group gap={4} w={56} wrap="nowrap">
                            <Text size="sm" fw={600} className="tabular">
                              {score}
                            </Text>
                            <IconStar
                              size={14}
                              fill="var(--mantine-color-yellow-5)"
                              color="var(--mantine-color-yellow-5)"
                              aria-hidden
                            />
                          </Group>
                          <Progress
                            value={share}
                            color={scoreColor(score)}
                            size="lg"
                            radius="xl"
                            style={{ flex: 1 }}
                            aria-hidden
                          />
                          <Text size="sm" w={90} ta="end" className="tabular">
                            {count}{' '}
                            <Text span size="xs" c="dimmed">
                              ({Math.round(share)}%)
                            </Text>
                          </Text>
                        </Group>
                      );
                    })}
                  </Stack>
                </SectionCard>
              </Grid.Col>
            </Grid>
          )}
          <DataTable
            columns={columns}
            rows={ratings.data?.items}
            rowKey={(r) => r.bookingId}
            rowStyle={(r) => (r.score <= 2 ? { backgroundColor: 'var(--mantine-color-red-light)' } : undefined)}
            loading={ratings.isPending}
            minWidth={980}
            empty={<EmptyState icon={<IconStarOff size={28} />} title={t('ratings.none')} />}
            paging={ratings.data && { page, pageSize, total: ratings.data.total, onChange: setPage }}
          />
        </>
      )}
    </>
  );
}
