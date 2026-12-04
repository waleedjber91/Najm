import { Anchor, Card, Grid, Group, Pagination, Progress, Rating as Stars, Select, Stack, Table, Text } from '@mantine/core';
import { DatePickerInput } from '@mantine/dates';
import { useQuery } from '@tanstack/react-query';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Link } from 'react-router';
import { api, query } from '../api/client';
import type { Employee, RatingPage } from '../api/types';
import { PageHeader, QueryState } from '../components/common';
import { formatDateTime } from '../lib/format';

const pageSize = 50;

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

  const reset = <T,>(set: (v: T) => void) => (v: T) => {
    set(v);
    setPage(1);
  };

  return (
    <>
      <PageHeader title={t('navEngagement.ratings')} />
      <Group align="flex-end" mb="md">
        <DatePickerInput type="range" label={t('bookings.dates')} value={range} onChange={reset(setRange)} allowSingleDateInRange clearable w={300} />
        <Select
          label={t('bookings.employee')}
          data={(employees.data ?? []).map((e) => ({ value: e.id, label: `${e.fullName} (${e.employeeCode})` }))}
          value={employeeId}
          onChange={reset(setEmployeeId)}
          clearable
          searchable
          placeholder={t('common.all')}
          w={220}
        />
        <Select
          label={t('ratings.score')}
          data={[
            { value: '2', label: t('ratings.lowOnly') },
            { value: '3', label: `${t('ratings.maxScore')} 3` },
            { value: '4', label: `${t('ratings.maxScore')} 4` },
          ]}
          value={maxScore}
          onChange={reset(setMaxScore)}
          clearable
          placeholder={t('common.all')}
          w={160}
        />
      </Group>

      <QueryState query={ratings}>
        {(data) => (
          <>
            <Grid mb="md">
              <Grid.Col span={{ base: 12, md: 4 }}>
                <Card withBorder h="100%">
                  <Text size="sm" c="dimmed">
                    {t('ratings.average')}
                  </Text>
                  <Group gap="xs" align="center">
                    <Text fz={32} fw={700}>
                      {data.summary.average?.toFixed(2) ?? '—'}
                    </Text>
                    <Stars value={data.summary.average ?? 0} fractions={4} readOnly />
                  </Group>
                  <Text size="sm" c="dimmed">
                    {t('ratings.count')}: {data.summary.count}
                  </Text>
                </Card>
              </Grid.Col>
              <Grid.Col span={{ base: 12, md: 8 }}>
                <Card withBorder h="100%">
                  <Stack gap={6}>
                    {[5, 4, 3, 2, 1].map((score) => {
                      const count = data.summary.distribution[score - 1] ?? 0;
                      return (
                        <Group key={score} gap="sm" wrap="nowrap">
                          <Text size="sm" w={60}>
                            {t('ratings.stars', { count: score })}
                          </Text>
                          <Progress
                            value={data.summary.count ? (count / data.summary.count) * 100 : 0}
                            color={score <= 2 ? 'red' : score === 3 ? 'yellow' : 'green'}
                            style={{ flex: 1 }}
                          />
                          <Text size="sm" w={40} ta="end">
                            {count}
                          </Text>
                        </Group>
                      );
                    })}
                  </Stack>
                </Card>
              </Grid.Col>
            </Grid>

            {data.items.length === 0 ? (
              <Text c="dimmed" py="lg">
                {t('common.empty')}
              </Text>
            ) : (
              <Table.ScrollContainer minWidth={800}>
                <Table verticalSpacing="sm" highlightOnHover>
                  <Table.Thead>
                    <Table.Tr>
                      <Table.Th>{t('ratings.score')}</Table.Th>
                      <Table.Th>{t('ratings.comment')}</Table.Th>
                      <Table.Th>{t('bookings.reference')}</Table.Th>
                      <Table.Th>{t('bookings.customer')}</Table.Th>
                      <Table.Th>{t('bookings.employee')}</Table.Th>
                      <Table.Th>{t('common.date')}</Table.Th>
                    </Table.Tr>
                  </Table.Thead>
                  <Table.Tbody>
                    {data.items.map((r) => (
                      <Table.Tr key={r.bookingId}>
                        <Table.Td>
                          <Stars value={r.score} readOnly size="sm" />
                        </Table.Td>
                        <Table.Td maw={360}>
                          <Text size="sm">{r.comment ?? '—'}</Text>
                        </Table.Td>
                        <Table.Td>
                          <Anchor component={Link} to={`/bookings/${r.bookingId}`} ff="monospace">
                            {r.reference}
                          </Anchor>
                        </Table.Td>
                        <Table.Td>
                          <Text size="sm">{r.customer.name ?? '—'}</Text>
                          <Text size="xs" c="dimmed" dir="ltr">
                            {r.customer.mobile}
                          </Text>
                        </Table.Td>
                        <Table.Td>{r.employee?.name ?? '—'}</Table.Td>
                        <Table.Td>
                          <Text size="sm">{formatDateTime(r.createdAt)}</Text>
                        </Table.Td>
                      </Table.Tr>
                    ))}
                  </Table.Tbody>
                </Table>
              </Table.ScrollContainer>
            )}
            {data.total > pageSize && (
              <Group justify="flex-end" mt="md">
                <Pagination value={page} total={Math.ceil(data.total / pageSize)} onChange={setPage} />
              </Group>
            )}
          </>
        )}
      </QueryState>
    </>
  );
}
