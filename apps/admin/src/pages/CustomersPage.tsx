import { Avatar, Badge, Button, Group, Modal, SimpleGrid, Stack, Text, TextInput, ThemeIcon, Title, Anchor, Card } from '@mantine/core';
import { useDebouncedValue } from '@mantine/hooks';
import { IconCalendarPlus, IconCar, IconHome, IconListDetails, IconUserCheck, IconUserOff, IconUsers } from '@tabler/icons-react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Link, useNavigate, useParams } from 'react-router';
import { api, query } from '../api/client';
import type { AdminBookingListItem, AdminBookingPage, CustomerDetail, CustomerSummary } from '../api/types';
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
  QueryState,
  Reference,
  SectionCard,
  StatusBadge,
  type Column,
} from '../components/ui';
import { confirmAction, notifyError, notifySaved } from '../lib/feedback';
import { formatDate, formatDateTime, initialOf } from '../lib/format';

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

  const columns: Column<CustomerSummary>[] = [
    {
      key: 'name',
      header: t('common.name'),
      render: (c) => <EntityLink to={`/customers/${c.id}`} name={c.fullName ?? '—'} />,
    },
    {
      key: 'mobile',
      header: t('employees.mobile'),
      render: (c) => (
        <Text size="sm" className="tabular">
          <span dir="ltr">{c.mobile}</span>
        </Text>
      ),
    },
    { key: 'joined', header: t('customers.joined'), render: (c) => formatDate(c.createdAt), nowrap: true },
    { key: 'status', header: t('common.status'), render: (c) => <StatusBadge active={c.isActive} /> },
  ];

  return (
    <>
      <PageHeader title={t('nav.customers')} subtitle={t('customers.subtitle')} />
      <FilterBar search={{ value: search, onChange: setSearch, placeholder: t('customers.searchHint') }} />
      {customers.isError ? (
        <ErrorCard message={customers.error.message} onRetry={() => void customers.refetch()} />
      ) : (
        <DataTable
          columns={columns}
          rows={customers.data}
          rowKey={(c) => c.id}
          onRowClick={(c) => void navigate(`/customers/${c.id}`)}
          rowLabel={(c) => c.fullName ?? c.mobile}
          loading={customers.isPending}
          minWidth={640}
          toolbar={
            customers.data && (
              <Text size="sm" c="dimmed">
                {t('customers.count', { count: customers.data.length })}
              </Text>
            )
          }
          empty={<EmptyState icon={<IconUsers size={28} />} title={t('customers.noResults')} hint={debounced ? t('customers.noResultsHint') : undefined} />}
        />
      )}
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

  const columns: Column<AdminBookingListItem>[] = [
    { key: 'ref', header: t('bookings.reference'), render: (b) => <Reference value={b.reference} />, nowrap: true },
    { key: 'when', header: t('bookings.when'), render: (b) => formatDateTime(b.startsAt), nowrap: true },
    { key: 'plate', header: t('bookings.vehicle'), render: (b) => <Plate value={b.plateNumber} /> },
    { key: 'package', header: t('bookings.package'), render: (b) => b.package },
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
    { key: 'total', header: t('bookings.total'), align: 'end', render: (b) => <Money value={b.totalPrice} size="sm" fw={600} /> },
  ];

  return (
    <QueryState query={customer}>
      {(c) => (
        <>
          <PageHeader
            breadcrumbs={[{ label: t('nav.customers'), to: '/customers' }, { label: c.fullName ?? c.mobile }]}
            title={
              <Group gap="md" wrap="nowrap">
                <Avatar size={52} radius="xl" color="brand" variant="light">
                  {initialOf(c.fullName)}
                </Avatar>
                <div>
                  <Title order={2}>{c.fullName ?? '—'}</Title>
                  <Text c="dimmed" size="sm" className="tabular">
                    <span dir="ltr">{c.mobile}</span>
                  </Text>
                </div>
              </Group>
            }
            badge={<StatusBadge active={c.isActive} />}
          >
            <AccountButton customerId={c.id} active={c.isActive} />
            <Button component={Link} to={`/bookings/new?customerId=${c.id}`} leftSection={<IconCalendarPlus size={16} />} disabled={!c.isActive}>
              {t('bookings.new')}
            </Button>
          </PageHeader>

          <SimpleGrid cols={{ base: 2, md: 4 }} spacing="md" mb="md">
            <Fact label={t('customers.joined')} value={formatDate(c.createdAt)} />
            <Fact label={t('nav.bookings')} value={bookings.data ? String(bookings.data.total) : '…'} />
            <Fact label={t('customers.vehicles')} value={String(c.vehicles.length)} />
            <Fact label={t('customers.addresses')} value={String(c.addresses.length)} />
          </SimpleGrid>

          <SimpleGrid cols={{ base: 1, md: 2 }} spacing="md" mb="md">
            <SectionCard title={t('customers.vehicles')} icon={<IconCar size={18} />}>
              {c.vehicles.length === 0 ? (
                <EmptyState compact icon={<IconCar size={20} />} title={t('common.empty')} />
              ) : (
                <Stack gap="xs">
                  {c.vehicles.map((v) => (
                    <Group key={v.id} gap="sm" wrap="nowrap" p="xs" style={{ border: '1px solid var(--app-border)', borderRadius: 'var(--mantine-radius-md)' }}>
                      <Plate value={v.plateNumber} />
                      <Stack gap={0} style={{ flex: 1, minWidth: 0 }}>
                        <Text size="sm" fw={500} truncate>
                          {v.make.name} {v.model.name} {v.year}
                        </Text>
                        <Text size="xs" c="dimmed">
                          {v.color.name} · {v.vehicleCategory.name}
                        </Text>
                      </Stack>
                      {v.isDefault && <Badge size="sm">{t('customers.default')}</Badge>}
                    </Group>
                  ))}
                </Stack>
              )}
            </SectionCard>
            <SectionCard title={t('customers.addresses')} icon={<IconHome size={18} />}>
              {c.addresses.length === 0 ? (
                <EmptyState compact icon={<IconHome size={20} />} title={t('common.empty')} />
              ) : (
                <Stack gap="xs">
                  {c.addresses.map((a) => (
                    <Group key={a.id} gap="sm" wrap="nowrap" align="flex-start" p="xs" style={{ border: '1px solid var(--app-border)', borderRadius: 'var(--mantine-radius-md)' }}>
                      <ThemeIcon variant="light" color="gray" radius="md" size={30}>
                        <IconHome size={16} />
                      </ThemeIcon>
                      <Stack gap={0} style={{ flex: 1, minWidth: 0 }}>
                        <Text size="sm" fw={600}>
                          {a.label}
                        </Text>
                        <Text size="xs" c="dimmed">
                          {[a.street, a.buildingNumber, a.floor, a.apartment, a.landmark].filter(Boolean).join(' · ') || '—'}
                        </Text>
                      </Stack>
                      {a.isDefault && <Badge size="sm">{t('customers.default')}</Badge>}
                    </Group>
                  ))}
                </Stack>
              )}
            </SectionCard>
          </SimpleGrid>

          <Group justify="space-between" mb="xs" mt="lg">
            <Group gap="sm">
              <ThemeIcon variant="light" radius="md" size={32}>
                <IconListDetails size={18} />
              </ThemeIcon>
              <Title order={4}>{t('customers.recentBookings')}</Title>
            </Group>
            <Anchor component={Link} to={`/bookings?customerId=${c.id}`} size="sm">
              {t('customers.allBookings')}
            </Anchor>
          </Group>
          {bookings.isError ? (
            <ErrorCard message={bookings.error.message} onRetry={() => void bookings.refetch()} />
          ) : (
            <DataTable
              columns={columns}
              rows={bookings.data?.items}
              rowKey={(b) => b.id}
              onRowClick={(b) => void navigate(`/bookings/${b.id}`)}
              rowLabel={(b) => t('bookings.openBooking', { reference: b.reference })}
              loading={bookings.isPending}
              minWidth={760}
              empty={<EmptyState compact title={t('bookings.noResults')} />}
            />
          )}
        </>
      )}
    </QueryState>
  );
}

function Fact({ label, value }: { label: string; value: string }) {
  return (
    <Card padding="md">
      <Text size="xs" c="dimmed" fw={500}>
        {label}
      </Text>
      <Text fw={700} size="lg" className="tabular">
        {value}
      </Text>
    </Card>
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
