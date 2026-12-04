import { Anchor, Button, Checkbox, Group, Pagination, Select, Stack, Table, Text, TextInput } from '@mantine/core';
import { DatePickerInput } from '@mantine/dates';
import { useDebouncedValue } from '@mantine/hooks';
import { IconPlus, IconSearch } from '@tabler/icons-react';
import { keepPreviousData, useQuery } from '@tanstack/react-query';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Link, useNavigate, useSearchParams } from 'react-router';
import { api, query } from '../api/client';
import { bookingStatuses, type AdminBookingPage, type Employee } from '../api/types';
import { AttentionBadge, BookingStatusBadge } from '../components/bookings';
import { PageHeader, QueryState } from '../components/common';
import { businessToday, formatDateTime, formatMoney } from '../lib/format';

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

  return (
    <>
      <PageHeader title={t('nav.bookings')}>
        <Button component={Link} to={`/bookings/new${customerId ? `?customerId=${customerId}` : ''}`} leftSection={<IconPlus size={16} />}>
          {t('bookings.new')}
        </Button>
      </PageHeader>

      <Stack gap="sm" mb="md">
        <Group align="flex-end" wrap="wrap">
          <TextInput
            label={t('common.search')}
            placeholder={t('bookings.searchHint')}
            leftSection={<IconSearch size={16} />}
            value={search}
            onChange={(e) => {
              setSearch(e.currentTarget.value);
              if (page !== 1) {
                update({});
              }
            }}
            w={260}
          />
          <DatePickerInput
            type="range"
            label={t('bookings.dates')}
            value={[from, to]}
            onChange={([start, end]) => update({ from: start, to: end ?? start })}
            clearable
            allowSingleDateInRange
            w={260}
          />
          <Select
            label={t('common.status')}
            data={bookingStatuses.map((s) => ({ value: s, label: t(`bookingStatus.${s}`) }))}
            value={status}
            onChange={(v) => update({ status: v })}
            clearable
            placeholder={t('common.all')}
            w={170}
          />
          <Select
            label={t('bookings.employee')}
            data={(employees.data ?? []).map((e) => ({ value: e.id, label: `${e.fullName} (${e.employeeCode})` }))}
            value={employeeId}
            onChange={(v) => update({ employeeId: v })}
            clearable
            searchable
            placeholder={t('common.all')}
            w={220}
          />
          <Checkbox
            label={t('bookings.needsAttentionOnly')}
            checked={needsAttention}
            onChange={(e) => update({ needsAttention: e.currentTarget.checked ? 'true' : null })}
            mb={8}
          />
        </Group>
        <Group gap="xs">
          <Button size="compact-sm" variant="light" onClick={() => update({ from: today, to: today })}>
            {t('bookings.today')}
          </Button>
          <Button size="compact-sm" variant="subtle" onClick={() => {
            setSearch('');
            setParams({}, { replace: true });
          }}>
            {t('bookings.clearFilters')}
          </Button>
          {customerId && (
            <Text size="sm" c="dimmed">
              {t('bookings.filteredByCustomer')}{' '}
              <Anchor size="sm" onClick={() => update({ customerId: null })}>
                ×
              </Anchor>
            </Text>
          )}
        </Group>
      </Stack>

      <QueryState query={bookings} isEmpty={(data) => data.items.length === 0}>
        {(data) => (
          <>
            <Table.ScrollContainer minWidth={900}>
              <Table highlightOnHover verticalSpacing="sm">
                <Table.Thead>
                  <Table.Tr>
                    <Table.Th>{t('bookings.reference')}</Table.Th>
                    <Table.Th>{t('bookings.when')}</Table.Th>
                    <Table.Th>{t('bookings.customer')}</Table.Th>
                    <Table.Th>{t('bookings.vehicle')}</Table.Th>
                    <Table.Th>{t('bookings.package')}</Table.Th>
                    <Table.Th>{t('bookings.area')}</Table.Th>
                    <Table.Th>{t('bookings.employee')}</Table.Th>
                    <Table.Th>{t('common.status')}</Table.Th>
                    <Table.Th>{t('bookings.total')}</Table.Th>
                  </Table.Tr>
                </Table.Thead>
                <Table.Tbody>
                  {data.items.map((b) => (
                    <Table.Tr key={b.id} style={{ cursor: 'pointer' }} onClick={() => void navigate(`/bookings/${b.id}`)}>
                      <Table.Td ff="monospace">{b.reference}</Table.Td>
                      <Table.Td>{formatDateTime(b.startsAt)}</Table.Td>
                      <Table.Td>
                        <Text size="sm">{b.customer.name ?? '—'}</Text>
                        <Text size="xs" c="dimmed" dir="ltr">
                          {b.customer.mobile}
                        </Text>
                      </Table.Td>
                      <Table.Td>
                        <Text size="sm" ff="monospace" dir="ltr">
                          {b.plateNumber}
                        </Text>
                        <Text size="xs" c="dimmed">
                          {b.vehicle}
                        </Text>
                      </Table.Td>
                      <Table.Td>{b.package}</Table.Td>
                      <Table.Td>{b.serviceArea}</Table.Td>
                      <Table.Td>{b.employee ? b.employee.name : <Text c="dimmed">—</Text>}</Table.Td>
                      <Table.Td>
                        <Group gap={4}>
                          <BookingStatusBadge status={b.status} />
                          {b.needsAttention && <AttentionBadge reason={b.attentionReason} />}
                        </Group>
                      </Table.Td>
                      <Table.Td>{formatMoney(b.totalPrice)}</Table.Td>
                    </Table.Tr>
                  ))}
                </Table.Tbody>
              </Table>
            </Table.ScrollContainer>
            <Group justify="space-between" mt="md">
              <Text size="sm" c="dimmed">
                {t('bookings.count', { count: data.total })}
              </Text>
              {data.total > pageSize && (
                <Pagination value={page} total={Math.ceil(data.total / pageSize)} onChange={(p) => update({ page: String(p) })} />
              )}
            </Group>
          </>
        )}
      </QueryState>
    </>
  );
}
