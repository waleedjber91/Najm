import { Anchor, Badge, Button, Card, Group, Modal, SimpleGrid, Stack, Table, Text, TextInput, Title } from '@mantine/core';
import { useDebouncedValue } from '@mantine/hooks';
import { IconCalendarPlus, IconSearch, IconUserCheck, IconUserOff } from '@tabler/icons-react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Link, useNavigate, useParams } from 'react-router';
import { api, query } from '../api/client';
import type { AdminBookingPage, CustomerDetail, CustomerSummary } from '../api/types';
import { AttentionBadge, BookingStatusBadge } from '../components/bookings';
import { PageHeader, QueryState, StatusBadge } from '../components/common';
import { confirmAction, notifyError, notifySaved } from '../lib/feedback';
import { formatDateTime, formatMoney } from '../lib/format';

/** Customer lookup by mobile or name (read-only; customers manage their own data in the app). */
export function CustomersPage() {
  const { t } = useTranslation();
  const navigate = useNavigate();
  const [search, setSearch] = useState('');
  const [debounced] = useDebouncedValue(search.trim(), 300);
  const customers = useQuery({
    queryKey: ['/admin/customers', debounced],
    queryFn: () => api.get<CustomerSummary[]>(`/admin/customers${query({ search: debounced })}`),
  });

  return (
    <>
      <PageHeader title={t('nav.customers')} />
      <TextInput
        placeholder={t('customers.searchHint')}
        leftSection={<IconSearch size={16} />}
        value={search}
        onChange={(e) => setSearch(e.currentTarget.value)}
        maw={400}
        mb="md"
      />
      <QueryState query={customers} isEmpty={(data) => data.length === 0}>
        {(data) => (
          <Table highlightOnHover verticalSpacing="sm">
            <Table.Thead>
              <Table.Tr>
                <Table.Th>{t('common.name')}</Table.Th>
                <Table.Th>{t('employees.mobile')}</Table.Th>
                <Table.Th>{t('customers.joined')}</Table.Th>
                <Table.Th>{t('common.status')}</Table.Th>
              </Table.Tr>
            </Table.Thead>
            <Table.Tbody>
              {data.map((c) => (
                <Table.Tr key={c.id} style={{ cursor: 'pointer' }} onClick={() => void navigate(`/customers/${c.id}`)}>
                  <Table.Td>{c.fullName ?? <Text c="dimmed">—</Text>}</Table.Td>
                  <Table.Td dir="ltr" ta="start">
                    {c.mobile}
                  </Table.Td>
                  <Table.Td>{formatDateTime(c.createdAt)}</Table.Td>
                  <Table.Td>
                    <StatusBadge active={c.isActive} />
                  </Table.Td>
                </Table.Tr>
              ))}
            </Table.Tbody>
          </Table>
        )}
      </QueryState>
    </>
  );
}

export function CustomerDetailPage() {
  const { id = '' } = useParams();
  const { t } = useTranslation();
  const navigate = useNavigate();
  const customer = useQuery({
    queryKey: ['/admin/customers', 'detail', id],
    queryFn: () => api.get<CustomerDetail>(`/admin/customers/${id}`),
  });
  const bookingsUrl = `/admin/bookings${query({ customerId: id, pageSize: 10 })}`;
  const bookings = useQuery({ queryKey: ['/admin/bookings', bookingsUrl], queryFn: () => api.get<AdminBookingPage>(bookingsUrl) });

  return (
    <>
      <Anchor component={Link} to="/customers" size="sm">
        ← {t('customers.back')}
      </Anchor>
      <QueryState query={customer}>
        {(c) => (
          <Stack mt="sm">
            <Group justify="space-between">
              <Group>
                <Title order={2}>{c.fullName ?? '—'}</Title>
                <Text c="dimmed" dir="ltr">
                  {c.mobile}
                </Text>
                <StatusBadge active={c.isActive} />
              </Group>
              <Group gap="xs">
                <AccountButton customerId={c.id} active={c.isActive} />
                <Button component={Link} to={`/bookings/new?customerId=${c.id}`} leftSection={<IconCalendarPlus size={16} />} disabled={!c.isActive}>
                  {t('bookings.new')}
                </Button>
              </Group>
            </Group>

            <SimpleGrid cols={{ base: 1, md: 2 }}>
              <Card withBorder>
                <Title order={5} mb="sm">
                  {t('customers.vehicles')}
                </Title>
                {c.vehicles.length === 0 && <Text c="dimmed">{t('common.empty')}</Text>}
                <Stack gap="xs">
                  {c.vehicles.map((v) => (
                    <Group key={v.id} gap="xs">
                      <Text ff="monospace" dir="ltr">
                        {v.plateNumber}
                      </Text>
                      <Text size="sm">
                        {v.make.name} {v.model.name} {v.year} · {v.color.name} · {v.vehicleCategory.name}
                      </Text>
                      {v.isDefault && <Badge size="xs">{t('customers.default')}</Badge>}
                    </Group>
                  ))}
                </Stack>
              </Card>
              <Card withBorder>
                <Title order={5} mb="sm">
                  {t('customers.addresses')}
                </Title>
                {c.addresses.length === 0 && <Text c="dimmed">{t('common.empty')}</Text>}
                <Stack gap="xs">
                  {c.addresses.map((a) => (
                    <div key={a.id}>
                      <Group gap="xs">
                        <Text fw={600}>{a.label}</Text>
                        {a.isDefault && <Badge size="xs">{t('customers.default')}</Badge>}
                      </Group>
                      <Text size="sm" c="dimmed">
                        {[a.street, a.buildingNumber, a.floor, a.apartment, a.landmark].filter(Boolean).join(' · ')}
                      </Text>
                    </div>
                  ))}
                </Stack>
              </Card>
            </SimpleGrid>

            <Card withBorder>
              <Group justify="space-between" mb="sm">
                <Title order={5}>{t('nav.bookings')}</Title>
                <Anchor component={Link} to={`/bookings?customerId=${c.id}`} size="sm">
                  {t('customers.allBookings')}
                </Anchor>
              </Group>
              <QueryState query={bookings} isEmpty={(data) => data.items.length === 0}>
                {(data) => (
                  <Table highlightOnHover>
                    <Table.Tbody>
                      {data.items.map((b) => (
                        <Table.Tr key={b.id} style={{ cursor: 'pointer' }} onClick={() => void navigate(`/bookings/${b.id}`)}>
                          <Table.Td ff="monospace">{b.reference}</Table.Td>
                          <Table.Td>{formatDateTime(b.startsAt)}</Table.Td>
                          <Table.Td dir="ltr" ff="monospace">
                            {b.plateNumber}
                          </Table.Td>
                          <Table.Td>{b.package}</Table.Td>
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
                )}
              </QueryState>
            </Card>
          </Stack>
        )}
      </QueryState>
    </>
  );
}

/** Deactivate (reason required) or re-activate a customer's sign-in. */
function AccountButton({ customerId, active }: { customerId: string; active: boolean }) {
  const { t } = useTranslation();
  const queryClient = useQueryClient();
  const [asking, setAsking] = useState(false);
  const [reason, setReason] = useState('');
  const change = useMutation({
    mutationFn: (activate: boolean) =>
      api.post<void>(`/admin/customers/${customerId}/${activate ? 'activate' : 'deactivate'}`, { reason: reason || null }),
    onSuccess: async (_, activate) => {
      await queryClient.invalidateQueries({ queryKey: ['/admin/customers'] });
      notifySaved(activate ? t('customerAccount.activated') : t('customerAccount.deactivated'));
      setAsking(false);
      setReason('');
    },
    onError: notifyError,
  });

  if (!active) {
    return (
      <Button
        variant="default"
        leftSection={<IconUserCheck size={16} />}
        loading={change.isPending}
        onClick={() => confirmAction(t('customerAccount.activateConfirm'), () => change.mutate(true), false)}
      >
        {t('customerAccount.activate')}
      </Button>
    );
  }
  return (
    <>
      <Button variant="default" color="red" leftSection={<IconUserOff size={16} />} onClick={() => setAsking(true)}>
        {t('customerAccount.deactivate')}
      </Button>
      <Modal opened={asking} onClose={() => setAsking(false)} title={t('customerAccount.deactivateTitle')}>
        <form
          onSubmit={(e) => {
            e.preventDefault();
            change.mutate(false);
          }}
        >
          <Stack>
            <Text size="sm">{t('customerAccount.deactivateHint')}</Text>
            <TextInput
              label={t('customerAccount.reason')}
              value={reason}
              onChange={(e) => setReason(e.currentTarget.value)}
              maxLength={300}
              required
              data-autofocus
            />
            <Group justify="flex-end">
              <Button variant="default" onClick={() => setAsking(false)}>
                {t('common.cancel')}
              </Button>
              <Button type="submit" color="red" loading={change.isPending} disabled={!reason.trim()}>
                {t('customerAccount.deactivate')}
              </Button>
            </Group>
          </Stack>
        </form>
      </Modal>
    </>
  );
}
