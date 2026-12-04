import { Anchor, Badge, Card, Grid, Group, Pagination, Select, SimpleGrid, Table, Text, Title } from '@mantine/core';
import { DatePickerInput } from '@mantine/dates';
import { useQuery, useQueryClient } from '@tanstack/react-query';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Link } from 'react-router';
import { api, query } from '../api/client';
import type { CashPage as CashPageData, CashPayment, CashSummary, Employee } from '../api/types';
import { PageHeader, QueryState } from '../components/common';
import { VoidModal } from '../components/visit';
import { businessToday, formatDate, formatDateTime, formatMoney } from '../lib/format';

const pageSize = 50;

/** Cash collected by employees: totals for handover/reconciliation, and every record with void. */
export function CashPage() {
  const { t } = useTranslation();
  const queryClient = useQueryClient();
  const today = businessToday();
  const [range, setRange] = useState<[string | null, string | null]>([today, today]);
  const [employeeId, setEmployeeId] = useState<string | null>(null);
  const [status, setStatus] = useState<string | null>(null);
  const [page, setPage] = useState(1);
  const [voiding, setVoiding] = useState<CashPayment | null>(null);
  const from = range[0] ?? today;
  const to = range[1] ?? from;

  const employees = useQuery({ queryKey: ['/admin/employees'], queryFn: () => api.get<Employee[]>('/admin/employees') });
  const summaryUrl = `/admin/payments/cash/summary${query({ from, to })}`;
  const summary = useQuery({ queryKey: ['/admin/payments/cash', summaryUrl], queryFn: () => api.get<CashSummary>(summaryUrl) });
  const listUrl = `/admin/payments/cash${query({ from, to, employeeId, status, page, pageSize })}`;
  const list = useQuery({ queryKey: ['/admin/payments/cash', listUrl], queryFn: () => api.get<CashPageData>(listUrl) });

  return (
    <>
      <PageHeader title={t('nav.cash')} />
      <Group align="flex-end" mb="md">
        <DatePickerInput
          type="range"
          label={t('bookings.dates')}
          value={range}
          onChange={(v) => {
            setRange(v);
            setPage(1);
          }}
          allowSingleDateInRange
          w={320}
        />
        <Select
          label={t('bookings.employee')}
          data={(employees.data ?? []).map((e) => ({ value: e.id, label: `${e.fullName} (${e.employeeCode})` }))}
          value={employeeId}
          onChange={(v) => {
            setEmployeeId(v);
            setPage(1);
          }}
          clearable
          searchable
          placeholder={t('common.all')}
          w={220}
        />
        <Select
          label={t('common.status')}
          data={[
            { value: 'Confirmed', label: t('payments.confirmed') },
            { value: 'Voided', label: t('payments.voided') },
          ]}
          value={status}
          onChange={(v) => {
            setStatus(v);
            setPage(1);
          }}
          clearable
          placeholder={t('common.all')}
          w={160}
        />
      </Group>

      <QueryState query={summary}>
        {(s) => (
          <Grid mb="md">
            <Grid.Col span={{ base: 12, md: 4 }}>
              <SimpleGrid cols={1}>
                <Card withBorder>
                  <Text size="sm" c="dimmed">
                    {t('payments.collected')}
                  </Text>
                  <Text fz={28} fw={700}>
                    {formatMoney(s.totals.confirmedAmount)} {t('common.jod')}
                  </Text>
                  <Text size="sm" c="dimmed">
                    {t('payments.counts', { count: s.totals.confirmedCount, voided: s.totals.voidedCount })}
                  </Text>
                </Card>
              </SimpleGrid>
            </Grid.Col>
            <Grid.Col span={{ base: 12, md: 4 }}>
              <Card withBorder h="100%">
                <Title order={6} mb="xs">
                  {t('payments.byEmployee')}
                </Title>
                {s.byEmployee.length === 0 && <Text c="dimmed">—</Text>}
                {s.byEmployee.map((e) => (
                  <Group key={e.employeeId} justify="space-between">
                    <Text size="sm">{e.employee ? `${e.employee.name} (${e.employee.code})` : e.employeeId}</Text>
                    <Text size="sm" fw={600}>
                      {formatMoney(e.amount)} · {e.count}
                    </Text>
                  </Group>
                ))}
              </Card>
            </Grid.Col>
            <Grid.Col span={{ base: 12, md: 4 }}>
              <Card withBorder h="100%">
                <Title order={6} mb="xs">
                  {t('payments.byDate')}
                </Title>
                {s.byDate.length === 0 && <Text c="dimmed">—</Text>}
                {s.byDate.map((d) => (
                  <Group key={d.date} justify="space-between">
                    <Text size="sm">{formatDate(d.date)}</Text>
                    <Text size="sm" fw={600}>
                      {formatMoney(d.amount)} · {d.count}
                    </Text>
                  </Group>
                ))}
              </Card>
            </Grid.Col>
          </Grid>
        )}
      </QueryState>

      <QueryState query={list} isEmpty={(data) => data.items.length === 0}>
        {(data) => (
          <>
            <Table.ScrollContainer minWidth={900}>
              <Table verticalSpacing="sm" highlightOnHover>
                <Table.Thead>
                  <Table.Tr>
                    <Table.Th>{t('payments.receipt')}</Table.Th>
                    <Table.Th>{t('payments.collectedAt')}</Table.Th>
                    <Table.Th>{t('bookings.reference')}</Table.Th>
                    <Table.Th>{t('bookings.customer')}</Table.Th>
                    <Table.Th>{t('bookings.employee')}</Table.Th>
                    <Table.Th>{t('payments.amount')}</Table.Th>
                    <Table.Th>{t('common.status')}</Table.Th>
                  </Table.Tr>
                </Table.Thead>
                <Table.Tbody>
                  {data.items.map((p) => (
                    <Table.Tr key={p.id}>
                      <Table.Td ff="monospace">{p.receiptNumber}</Table.Td>
                      <Table.Td>{formatDateTime(p.collectedAt)}</Table.Td>
                      <Table.Td>
                        <Anchor component={Link} to={`/bookings/${p.bookingId}`} ff="monospace">
                          {p.bookingReference}
                        </Anchor>
                      </Table.Td>
                      <Table.Td>{p.customerName ?? '—'}</Table.Td>
                      <Table.Td>
                        {p.employee?.name ?? '—'}
                        {p.recordedBy === 'Admin' && (
                          <Text size="xs" c="dimmed">
                            {t('payments.byAdmin')}: {p.note}
                          </Text>
                        )}
                      </Table.Td>
                      <Table.Td td={p.status === 'Voided' ? 'line-through' : undefined}>
                        {formatMoney(p.amount)} {p.currency}
                      </Table.Td>
                      <Table.Td>
                        {p.status === 'Voided' ? (
                          <Badge color="red" variant="light" title={p.voidReason ?? ''}>
                            {t('payments.voided')}
                          </Badge>
                        ) : (
                          <Group gap={4}>
                            <Badge color="green" variant="light">
                              {t('payments.confirmed')}
                            </Badge>
                            <Anchor size="xs" c="red" onClick={() => setVoiding(p)}>
                              {t('payments.void')}
                            </Anchor>
                          </Group>
                        )}
                      </Table.Td>
                    </Table.Tr>
                  ))}
                </Table.Tbody>
              </Table>
            </Table.ScrollContainer>
            {data.total > pageSize && (
              <Group justify="flex-end" mt="md">
                <Pagination value={page} total={Math.ceil(data.total / pageSize)} onChange={setPage} />
              </Group>
            )}
          </>
        )}
      </QueryState>
      {voiding && (
        <VoidModal
          payment={voiding}
          onClose={() => setVoiding(null)}
          onDone={() => queryClient.invalidateQueries({ queryKey: ['/admin/payments/cash'] })}
        />
      )}
    </>
  );
}
