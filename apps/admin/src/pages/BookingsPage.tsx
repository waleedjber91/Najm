import { Button, Chip, Group, Select, Stack, Switch, Text } from '@mantine/core';
import { DatePickerInput } from '@mantine/dates';
import { useDebouncedValue } from '@mantine/hooks';
import { IconCalendarOff, IconPlus } from '@tabler/icons-react';
import { keepPreviousData, useQuery } from '@tanstack/react-query';
import dayjs from 'dayjs';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Link, useNavigate, useSearchParams } from 'react-router';
import { api, query } from '../api/client';
import { bookingStatuses, type AdminBookingListItem, type AdminBookingPage, type Employee } from '../api/types';
import {
  AttentionBadge,
  BookingStatusBadge,
  DataTable,
  EmptyState,
  EntityLink,
  ErrorCard,
  FilterBar,
  Money,
  PageHeader,
  Plate,
  Reference,
  type ActiveFilter,
  type Column,
} from '../components/ui';
import { businessToday, formatDate, formatTime, inBusinessTime } from '../lib/format';

const pageSize = 25;

/** All bookings with filters. Filters live in the URL so links (dashboard, customers) can open a filtered list. */
export function BookingsPage() {
  const { t } = useTranslation();
  const navigate = useNavigate();
  const [params, setParams] = useSearchParams();
  const from = params.get('from');
  const to = params.get('to');
  const status = params.get('status');
  const employeeId = params.get('employeeId');
  const customerId = params.get('customerId');
  const needsAttention = params.get('needsAttention') === 'true';
  const page = Number(params.get('page') ?? '1');

  const [search, setSearch] = useState(params.get('search') ?? '');
  const [debouncedSearch] = useDebouncedValue(search.trim(), 400);

  const update = (changes: Record<string, string | null>) =>
    setParams(
      (current) => {
        const next = new URLSearchParams(current);
        for (const [key, value] of Object.entries(changes)) {
          if (value) {
            next.set(key, value);
          } else {
            next.delete(key);
          }
        }
        if (!('page' in changes)) {
          next.delete('page');
        }
        return next;
      },
      { replace: true },
    );

  const employees = useQuery({ queryKey: ['/admin/employees'], queryFn: () => api.get<Employee[]>('/admin/employees') });
  const url = `/admin/bookings${query({
    from,
    to,
    status,
    employeeId,
    customerId,
    needsAttention: needsAttention ? 'true' : null,
    search: debouncedSearch,
    page,
    pageSize,
  })}`;
  const bookings = useQuery({
    queryKey: ['/admin/bookings', url],
    queryFn: () => api.get<AdminBookingPage>(url),
    placeholderData: keepPreviousData,
  });

  const today = businessToday();
  const tomorrow = dayjs(today).add(1, 'day').format('YYYY-MM-DD');
  const weekEnd = dayjs(today).add(6, 'day').format('YYYY-MM-DD');
  const presets = [
    { value: 'today', label: t('bookings.today'), from: today, to: today },
    { value: 'tomorrow', label: t('bookings.tomorrow'), from: tomorrow, to: tomorrow },
    { value: 'week', label: t('bookings.next7Days'), from: today, to: weekEnd },
  ];
  const preset = presets.find((p) => p.from === from && p.to === to)?.value ?? null;
  const employeeName = (id: string) => employees.data?.find((e) => e.id === id)?.fullName ?? '…';

  const clearAll = () => {
    setSearch('');
    setParams({}, { replace: true });
  };

  const active: ActiveFilter[] = [
    ...(from
      ? [{ key: 'dates', label: from === to ? formatDate(from) : `${formatDate(from)} – ${formatDate(to ?? from)}`, onRemove: () => update({ from: null, to: null }) }]
      : []),
    ...(status ? [{ key: 'status', label: t(`bookingStatus.${status}`), onRemove: () => update({ status: null }) }] : []),
    ...(employeeId ? [{ key: 'employee', label: employeeName(employeeId), onRemove: () => update({ employeeId: null }) }] : []),
    ...(customerId ? [{ key: 'customer', label: t('bookings.filteredByCustomer'), onRemove: () => update({ customerId: null }) }] : []),
    ...(needsAttention ? [{ key: 'attention', label: t('bookings.needsAttention'), onRemove: () => update({ needsAttention: null }) }] : []),
    ...(search.trim() ? [{ key: 'search', label: `“${search.trim()}”`, onRemove: () => setSearch('') }] : []),
  ];

  const columns: Column<AdminBookingListItem>[] = [
    {
      key: 'reference',
      header: t('bookings.reference'),
      render: (b) => <Reference value={b.reference} size="sm" />,
      nowrap: true,
    },
    {
      key: 'when',
      header: t('bookings.when'),
      nowrap: true,
      render: (b) => (
        <Stack gap={0}>
          <Text size="sm" fw={600} dir="ltr" ta="start" className="tabular">
            {formatTime(b.startsAt)}–{formatTime(b.endsAt)}
          </Text>
          <Text size="xs" c="dimmed">
            {inBusinessTime(b.startsAt).format('ddd D MMM')}
          </Text>
        </Stack>
      ),
    },
    {
      key: 'customer',
      header: t('bookings.customer'),
      render: (b) => <EntityLink to={`/customers/${b.customer.id}`} name={b.customer.name ?? '—'} sub={b.customer.mobile} />,
    },
    {
      key: 'vehicle',
      header: t('bookings.vehicle'),
      render: (b) => (
        <Stack gap={2} align="flex-start">
          <Plate value={b.plateNumber} />
          <Text size="xs" c="dimmed" lineClamp={1}>
            {b.vehicle}
          </Text>
        </Stack>
      ),
    },
    {
      key: 'service',
      header: t('bookings.package'),
      render: (b) => (
        <Stack gap={0}>
          <Text size="sm">{b.package}</Text>
          <Text size="xs" c="dimmed">
            {b.serviceArea}
          </Text>
        </Stack>
      ),
    },
    {
      key: 'employee',
      header: t('bookings.employee'),
      render: (b) =>
        b.employee ? (
          <EntityLink to={`/employees/${b.employee.id}`} name={b.employee.name} sub={b.employee.code} color="indigo" />
        ) : (
          <Text size="sm" c="orange" fw={500}>
            {t('bookings.unassigned')}
          </Text>
        ),
    },
    {
      key: 'status',
      header: t('common.status'),
      render: (b) => (
        <Group gap={4}>
          <BookingStatusBadge status={b.status} />
          {b.needsAttention && <AttentionBadge reason={b.attentionReason} />}
        </Group>
      ),
    },
    {
      key: 'total',
      header: t('bookings.total'),
      align: 'end',
      nowrap: true,
      render: (b) => <Money value={b.totalPrice} fw={600} size="sm" />,
    },
  ];

  return (
    <>
      <PageHeader title={t('nav.bookings')} subtitle={t('bookings.subtitle')}>
        <Button component={Link} to={`/bookings/new${customerId ? `?customerId=${customerId}` : ''}`} leftSection={<IconPlus size={16} />}>
          {t('bookings.new')}
        </Button>
      </PageHeader>

      <FilterBar
        search={{
          value: search,
          placeholder: t('bookings.searchHint'),
          onChange: (value) => {
            setSearch(value);
            if (page !== 1) {
              update({});
            }
          },
        }}
        presets={
          <Chip.Group
            multiple={false}
            value={preset}
            onChange={(v) => {
              const p = presets.find((x) => x.value === v);
              if (p) update({ from: p.from, to: p.to });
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
        onClearAll={clearAll}
      >
        <DatePickerInput
          type="range"
          valueFormat="D MMM YYYY"
          aria-label={t('bookings.dates')}
          placeholder={t('bookings.dates')}
          value={[from, to]}
          onChange={([start, end]) => update({ from: start, to: end ?? start })}
          clearable
          allowSingleDateInRange
          w={240}
        />
        <Select
          aria-label={t('common.status')}
          data={bookingStatuses.map((s) => ({ value: s, label: t(`bookingStatus.${s}`) }))}
          value={status}
          onChange={(v) => update({ status: v })}
          clearable
          placeholder={`${t('common.status')}: ${t('common.all')}`}
          w={180}
        />
        <Select
          aria-label={t('bookings.employee')}
          data={(employees.data ?? []).map((e) => ({ value: e.id, label: `${e.fullName} (${e.employeeCode})` }))}
          value={employeeId}
          onChange={(v) => update({ employeeId: v })}
          clearable
          searchable
          placeholder={`${t('bookings.employee')}: ${t('common.all')}`}
          w={220}
        />
        <Switch
          label={t('bookings.needsAttentionOnly')}
          color="orange"
          checked={needsAttention}
          onChange={(e) => update({ needsAttention: e.currentTarget.checked ? 'true' : null })}
          mb={6}
        />
      </FilterBar>

      {bookings.isError ? (
        <ErrorCard message={bookings.error.message} onRetry={() => void bookings.refetch()} />
      ) : (
        <DataTable
          columns={columns}
          rows={bookings.data?.items}
          rowKey={(b) => b.id}
          onRowClick={(b) => void navigate(`/bookings/${b.id}`)}
          rowLabel={(b) => t('bookings.openBooking', { reference: b.reference })}
          rowStyle={(b) => (b.needsAttention ? { backgroundColor: 'var(--mantine-color-orange-light)' } : undefined)}
          loading={bookings.isPending}
          minWidth={1060}
          empty={
            <EmptyState
              icon={<IconCalendarOff size={28} />}
              title={t('bookings.noResults')}
              hint={active.length > 0 ? t('bookings.noResultsHint') : undefined}
              action={active.length > 0 ? { label: t('common.clearAll'), onClick: clearAll } : undefined}
            />
          }
          toolbar={
            bookings.data && (
              <Text size="sm" c="dimmed">
                {t('bookings.count', { count: bookings.data.total })}
              </Text>
            )
          }
          paging={
            bookings.data && {
              page,
              pageSize,
              total: bookings.data.total,
              onChange: (p) => update({ page: String(p) }),
            }
          }
        />
      )}
    </>
  );
}
