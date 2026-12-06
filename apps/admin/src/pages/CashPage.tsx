import { Anchor, Badge, Button, Chip, Grid, Group, Progress, Select, Stack, Text, Tooltip } from '@mantine/core';
import { DatePickerInput } from '@mantine/dates';
import { IconCalendarStats, IconCash, IconReceiptOff, IconUsers } from '@tabler/icons-react';
import { useQuery, useQueryClient } from '@tanstack/react-query';
import dayjs from 'dayjs';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Link } from 'react-router';
import { api, query } from '../api/client';
import type { CashPage as CashPageData, CashPayment, CashSummary, Employee } from '../api/types';
import {
  DataTable,
  EmptyState,
  ErrorCard,
  FilterBar,
  LoadingSkeleton,
  Money,
  PageHeader,
  SectionCard,
  StatCard,
  type ActiveFilter,
  type Column,
} from '../components/ui';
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

  const yesterday = dayjs(today).subtract(1, 'day').format('YYYY-MM-DD');
  const presets = [
    { value: 'today', label: t('bookings.today'), from: today, to: today },
    { value: 'yesterday', label: t('payments.yesterday'), from: yesterday, to: yesterday },
    { value: 'week', label: t('payments.last7Days'), from: dayjs(today).subtract(6, 'day').format('YYYY-MM-DD'), to: today },
  ];
  const preset = presets.find((p) => p.from === from && p.to === to)?.value ?? null;
  const setDates = (value: [string | null, string | null]) => {
    setRange(value);
    setPage(1);
  };

  const active: ActiveFilter[] = [
    ...(employeeId
      ? [
          {
            key: 'employee',
            label: employees.data?.find((e) => e.id === employeeId)?.fullName ?? '…',
            onRemove: () => {
              setEmployeeId(null);
              setPage(1);
            },
          },
        ]
      : []),
    ...(status
      ? [
          {
            key: 'status',
            label: status === 'Voided' ? t('payments.voided') : t('payments.confirmed'),
            onRemove: () => {
              setStatus(null);
              setPage(1);
            },
          },
        ]
      : []),
  ];

  const columns: Column<CashPayment>[] = [
    {
      key: 'receipt',
      header: t('payments.receipt'),
      nowrap: true,
      render: (p) => (
        <Text size="sm" ff="var(--app-mono)" fw={600} dir="ltr">
          {p.receiptNumber}
        </Text>
      ),
    },
    { key: 'at', header: t('payments.collectedAt'), nowrap: true, render: (p) => formatDateTime(p.collectedAt) },
    {
      key: 'booking',
      header: t('bookings.reference'),
      render: (p) => (
        <Anchor component={Link} to={`/bookings/${p.bookingId}`} ff="var(--app-mono)" size="sm" fw={600}>
          {p.bookingReference}
        </Anchor>
      ),
    },
    { key: 'customer', header: t('bookings.customer'), render: (p) => p.customerName ?? '—' },
    {
      key: 'employee',
      header: t('bookings.employee'),
      render: (p) => (
        <>
          <Text size="sm">{p.employee?.name ?? '—'}</Text>
          {p.recordedBy === 'Admin' && (
            <Text size="xs" c="dimmed">
              {t('payments.byAdmin')}: {p.note}
            </Text>
          )}
        </>
      ),
    },
    {
      key: 'amount',
      header: t('payments.amount'),
      align: 'end',
      nowrap: true,
      render: (p) => (
        <Money value={p.amount} currency={p.currency} fw={600} size="sm" td={p.status === 'Voided' ? 'line-through' : undefined} c={p.status === 'Voided' ? 'dimmed' : undefined} />
      ),
    },
    {
      key: 'status',
      header: t('common.status'),
      render: (p) =>
        p.status === 'Voided' ? (
          <Tooltip label={p.voidReason ?? ''} disabled={!p.voidReason}>
            <Badge color="red">{t('payments.voided')}</Badge>
          </Tooltip>
        ) : (
          <Group gap={6} wrap="nowrap">
            <Badge color="green">{t('payments.confirmed')}</Badge>
            <Button size="compact-xs" variant="subtle" color="red" onClick={() => setVoiding(p)}>
              {t('payments.void')}
            </Button>
          </Group>
        ),
    },
  ];

  return (
    <>
      <PageHeader title={t('nav.cash')} subtitle={t('payments.subtitle')} />

      <FilterBar
        presets={
          <Chip.Group
            multiple={false}
            value={preset}
            onChange={(v) => {
              const p = presets.find((x) => x.value === v);
              if (p) setDates([p.from, p.to]);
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
        }
        active={active}
        onClearAll={() => {
          setEmployeeId(null);
          setStatus(null);
          setPage(1);
        }}
      >
        <DatePickerInput
          type="range"
          valueFormat="D MMM YYYY"
          aria-label={t('bookings.dates')}
          value={range}
          onChange={setDates}
          allowSingleDateInRange
          w={260}
        />
        <Select
          aria-label={t('bookings.employee')}
          data={(employees.data ?? []).map((e) => ({ value: e.id, label: `${e.fullName} (${e.employeeCode})` }))}
          value={employeeId}
          onChange={(v) => {
            setEmployeeId(v);
            setPage(1);
          }}
          clearable
          searchable
          placeholder={`${t('bookings.employee')}: ${t('common.all')}`}
          w={220}
        />
        <Select
          aria-label={t('common.status')}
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
          placeholder={`${t('common.status')}: ${t('common.all')}`}
          w={170}
        />
      </FilterBar>

      {summary.isError ? (
        <ErrorCard message={summary.error.message} onRetry={() => void summary.refetch()} />
      ) : !summary.data ? (
        <LoadingSkeleton kind="cards" />
      ) : (
        <Grid gap="md" mb="md">
          <Grid.Col span={{ base: 12, md: 4 }}>
            <StatCard
              label={t('payments.collected')}
              value={
                <>
                  {formatMoney(summary.data.totals.confirmedAmount)}{' '}
                  <Text span c="dimmed" fz="md" fw={500}>
                    {t('common.jod')}
                  </Text>
                </>
              }
              icon={<IconCash size={20} />}
              color="green"
              hint={t('payments.counts', { count: summary.data.totals.confirmedCount, voided: summary.data.totals.voidedCount })}
              sparkline={summary.data.byDate.length > 1 ? summary.data.byDate.map((d) => d.amount) : undefined}
            />
          </Grid.Col>
          <Grid.Col span={{ base: 12, md: 4 }}>
            <SectionCard title={t('payments.byEmployee')} icon={<IconUsers size={18} />} h="100%">
              <BarList
                items={summary.data.byEmployee.map((e) => ({
                  key: e.employeeId,
                  label: e.employee ? e.employee.name : e.employeeId,
                  amount: e.amount,
                  count: e.count,
                }))}
              />
            </SectionCard>
          </Grid.Col>
          <Grid.Col span={{ base: 12, md: 4 }}>
            <SectionCard title={t('payments.byDate')} icon={<IconCalendarStats size={18} />} h="100%">
              <BarList items={summary.data.byDate.map((d) => ({ key: d.date, label: formatDate(d.date), amount: d.amount, count: d.count }))} />
            </SectionCard>
          </Grid.Col>
        </Grid>
      )}

      {list.isError ? (
        <ErrorCard message={list.error.message} onRetry={() => void list.refetch()} />
      ) : (
        <DataTable
          columns={columns}
          rows={list.data?.items}
          rowKey={(p) => p.id}
          rowStyle={(p) => (p.status === 'Voided' ? { opacity: 0.7 } : undefined)}
          loading={list.isPending}
          minWidth={960}
          empty={<EmptyState icon={<IconReceiptOff size={28} />} title={t('payments.noneInRange')} />}
          paging={list.data && { page, pageSize, total: list.data.total, onChange: setPage }}
        />
      )}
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

/** Amounts as a ranked list with a bar each (the numbers are shown, the bar only compares them). */
function BarList({ items }: { items: { key: string; label: string; amount: number; count: number }[] }) {
  const { t } = useTranslation();
  if (items.length === 0) {
    return (
      <Text size="sm" c="dimmed">
        {t('payments.none')}
      </Text>
    );
  }
  const max = Math.max(...items.map((i) => i.amount), 1);
  return (
    <Stack gap="sm">
      {items.map((i) => (
        <div key={i.key}>
          <Group justify="space-between" wrap="nowrap" gap="xs" mb={4}>
            <Text size="sm" truncate>
              {i.label}
            </Text>
            <Text size="sm" fw={600} className="tabular" style={{ whiteSpace: 'nowrap' }}>
              {formatMoney(i.amount)}{' '}
              <Text span size="xs" c="dimmed" fw={400}>
                · {i.count}
              </Text>
            </Text>
          </Group>
          <Progress value={(i.amount / max) * 100} size="sm" color="green" aria-hidden />
        </div>
      ))}
    </Stack>
  );
}
