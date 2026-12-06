import {
  Alert,
  Box,
  Button,
  Card,
  Checkbox,
  Chip,
  Divider,
  Grid,
  Group,
  MultiSelect,
  SegmentedControl,
  Select,
  Stack,
  Text,
  TextInput,
  Textarea,
  ThemeIcon,
  Title,
} from '@mantine/core';
import { DatePickerInput } from '@mantine/dates';
import { useDebouncedValue } from '@mantine/hooks';
import { useMutation, useQueries, useQuery } from '@tanstack/react-query';
import { IconCheck, IconReceipt, IconSearch, IconUserOff } from '@tabler/icons-react';
import { useState, type ReactNode } from 'react';
import { useTranslation } from 'react-i18next';
import { useNavigate, useSearchParams } from 'react-router';
import { api, query } from '../api/client';
import type {
  AdminBooking,
  Availability,
  CustomerDetail,
  CustomerSummary,
  CustomerVehicle,
  Extra,
  GeoPoint,
  Package,
  Quote,
  ServiceArea,
} from '../api/types';
import { PointPicker } from '../components/AreaMap';
import { EmptyState, EntityLink, Money, PageHeader, Plate, QueryState } from '../components/ui';
import { notifyError, notifySaved } from '../lib/feedback';
import { businessToday, formatDate, formatMoney, formatTime, useLocalName } from '../lib/format';

interface Item {
  include: boolean;
  packageId: string | null;
  extraIds: string[];
  startsAt: string | null;
}

/** Book on a customer's behalf (phone bookings): their saved vehicles and addresses, same rules as the app. */
export function NewBookingPage() {
  const { t } = useTranslation();
  const [params, setParams] = useSearchParams();
  const customerId = params.get('customerId');

  const [search, setSearch] = useState('');
  const [debounced] = useDebouncedValue(search.trim(), 300);
  const results = useQuery({
    queryKey: ['/admin/customers', debounced],
    queryFn: () => api.get<CustomerSummary[]>(`/admin/customers${query({ search: debounced })}`),
    enabled: debounced.length >= 3,
  });
  const customer = useQuery({
    queryKey: ['/admin/customers', 'detail', customerId],
    queryFn: () => api.get<CustomerDetail>(`/admin/customers/${customerId}`),
    enabled: !!customerId,
  });

  const customerStep = (
    <StepCard n={1} title={t('bookings.stepCustomer')} done={!!customer.data}>
      <Stack gap="sm">
        <Select
          aria-label={t('bookings.customer')}
          placeholder={t('customers.searchHint')}
          leftSection={<IconSearch size={16} />}
          searchable
          searchValue={search}
          onSearchChange={setSearch}
          filter={({ options }) => options}
          data={(results.data ?? []).map((c) => ({ value: c.id, label: `${c.fullName ?? '—'} · ${c.mobile}` }))}
          value={null}
          onChange={(v) => {
            if (v) {
              setParams({ customerId: v }, { replace: true });
              setSearch('');
            }
          }}
          nothingFoundMessage={debounced.length >= 3 ? t('common.empty') : t('customers.typeMore')}
          maw={480}
        />
        {customer.data && (
          <EntityLink to={`/customers/${customer.data.id}`} name={customer.data.fullName ?? '—'} sub={customer.data.mobile} />
        )}
      </Stack>
    </StepCard>
  );

  return (
    <>
      <PageHeader
        breadcrumbs={[{ label: t('nav.bookings'), to: '/bookings' }, { label: t('bookings.new') }]}
        title={t('bookings.new')}
        subtitle={t('bookings.newSubtitle')}
      />
      {customerId ? (
        <QueryState query={customer}>{(c) => <BookingForm key={c.id} customer={c} customerStep={customerStep} />}</QueryState>
      ) : (
        <Grid gap="md">
          <Grid.Col span={{ base: 12, lg: 8 }}>{customerStep}</Grid.Col>
          <Grid.Col span={{ base: 12, lg: 4 }}>
            <Card>
              <EmptyState compact icon={<IconReceipt size={20} />} title={t('bookings.summary')} hint={t('bookings.summaryEmpty')} />
            </Card>
          </Grid.Col>
        </Grid>
      )}
    </>
  );
}

/** A numbered step of the form; the number turns into a check once the step is done. */
function StepCard({ n, title, done, children }: { n: number; title: string; done: boolean; children: ReactNode }) {
  return (
    <Card>
      <Group gap="sm" mb="md" wrap="nowrap">
        <ThemeIcon size={28} radius="xl" variant={done ? 'filled' : 'light'} color={done ? 'green' : 'brand'} aria-hidden>
          {done ? <IconCheck size={16} /> : <Text size="sm" fw={700}>{n}</Text>}
        </ThemeIcon>
        <Title order={4}>{title}</Title>
      </Group>
      {children}
    </Card>
  );
}

/** The availability request of one vehicle (also read from the cache by the summary). */
function availabilityUrl(item: Item, vehicle: CustomerVehicle, point: GeoPoint | null, date: string | null) {
  return item.include && item.packageId && point && date
    ? `/availability${query({
        date,
        latitude: point.latitude,
        longitude: point.longitude,
        vehicleCategoryId: vehicle.vehicleCategory.id,
        packageId: item.packageId,
        extraIds: item.extraIds,
      })}`
    : null;
}

function BookingForm({ customer, customerStep }: { customer: CustomerDetail; customerStep: ReactNode }) {
  const { t } = useTranslation();
  const localName = useLocalName();
  const navigate = useNavigate();
  const areas = useQuery({ queryKey: ['/admin/service-areas'], queryFn: () => api.get<ServiceArea[]>('/admin/service-areas') });
  const packages = useQuery({ queryKey: ['/admin/catalog/packages'], queryFn: () => api.get<Package[]>('/admin/catalog/packages') });
  const extras = useQuery({ queryKey: ['/admin/catalog/extras'], queryFn: () => api.get<Extra[]>('/admin/catalog/extras') });

  const defaultAddress = customer.addresses.find((a) => a.isDefault) ?? customer.addresses[0];
  const [locationMode, setLocationMode] = useState<'saved' | 'pin'>(defaultAddress ? 'saved' : 'pin');
  const [addressId, setAddressId] = useState<string | null>(defaultAddress?.id ?? null);
  const [pin, setPin] = useState<GeoPoint | null>(null);
  const [locationNotes, setLocationNotes] = useState('');
  const [date, setDate] = useState<string | null>(businessToday());
  const [notes, setNotes] = useState('');
  const [idempotencyKey] = useState(() => crypto.randomUUID());
  const [couponCode, setCouponCode] = useState('');
  const [quote, setQuote] = useState<Quote | null>(null);
  const [items, setItems] = useState<Record<string, Item>>(() =>
    Object.fromEntries(
      customer.vehicles.map((v) => [v.id, { include: v.isDefault || customer.vehicles.length === 1, packageId: null, extraIds: [], startsAt: null }]),
    ),
  );

  const address = customer.addresses.find((a) => a.id === addressId);
  const point: GeoPoint | null =
    locationMode === 'saved' ? (address ? { latitude: address.latitude, longitude: address.longitude } : null) : pin;
  const update = (vehicleId: string, changes: Partial<Item>) => {
    setItems((current) => ({ ...current, [vehicleId]: { ...current[vehicleId], ...changes } }));
    setQuote(null);
  };
  // A chosen slot belongs to one date and location; changing either means choosing again.
  const clearSlots = () =>
    setItems((current) => Object.fromEntries(Object.entries(current).map(([id, item]) => [id, { ...item, startsAt: null }])));

  const chosen = customer.vehicles.filter((v) => items[v.id]?.include);
  const ready = point && chosen.length > 0 && chosen.every((v) => items[v.id].packageId && items[v.id].startsAt);

  const create = useMutation({
    mutationFn: () =>
      api.post<{ groupId: string; bookings: AdminBooking[] }>(
        '/admin/bookings',
        {
          customerId: customer.id,
          location:
            locationMode === 'saved'
              ? { addressId, notes: locationNotes || null }
              : { latitude: pin!.latitude, longitude: pin!.longitude, notes: locationNotes || null },
          items: chosen.map((v) => ({
            vehicleId: v.id,
            packageId: items[v.id].packageId,
            extraIds: items[v.id].extraIds,
            startsAt: items[v.id].startsAt,
          })),
          notes: notes || null,
          couponCode: couponCode.trim() || null,
        },
        { 'Idempotency-Key': idempotencyKey },
      ),
    onSuccess: (result) => {
      notifySaved(t('bookings.created', { count: result.bookings.length }));
      void navigate(
        result.bookings.length === 1 ? `/bookings/${result.bookings[0].booking.id}` : `/bookings?customerId=${customer.id}`,
      );
    },
    onError: notifyError,
  });

  const checkCoupon = useMutation({
    mutationFn: () =>
      api.post<Quote>('/admin/bookings/quote', {
        customerId: customer.id,
        items: chosen
          .filter((v) => items[v.id].packageId)
          .map((v) => ({ vehicleId: v.id, packageId: items[v.id].packageId, extraIds: items[v.id].extraIds })),
        couponCode: couponCode.trim(),
      }),
    onSuccess: setQuote,
    onError: (error) => {
      setQuote(null);
      notifyError(error);
    },
  });

  // Prices for the summary, from the availability answers the vehicle cards already loaded (no extra requests).
  const priced = useQueries({
    queries: chosen.map((v) => {
      const url = availabilityUrl(items[v.id], v, point, date);
      return { queryKey: ['availability', url], queryFn: () => api.get<Availability>(url!), enabled: false };
    }),
  });
  const estimate = priced.reduce((sum, q) => sum + (q.data?.totalPrice ?? 0), 0);
  const allPriced = chosen.length > 0 && priced.every((q) => q.data);
  const packageName = (id: string | null) => localName((packages.data ?? []).find((p) => p.id === id));

  if (customer.vehicles.length === 0) {
    return (
      <Grid gap="md">
        <Grid.Col span={{ base: 12, lg: 8 }}>
          <Stack gap="md">
            {customerStep}
            <Card>
              <EmptyState compact icon={<IconUserOff size={20} />} title={t('bookings.noVehicles')} />
            </Card>
          </Stack>
        </Grid.Col>
      </Grid>
    );
  }

  return (
    <Grid gap="md">
      <Grid.Col span={{ base: 12, lg: 8 }}>
        <Stack gap="md">
          {customerStep}

          <StepCard n={2} title={t('bookings.stepWhere')} done={!!point && !!date}>
            <Stack gap="sm">
              <SegmentedControl
                value={locationMode}
                onChange={(v) => {
                  setLocationMode(v as 'saved' | 'pin');
                  clearSlots();
                }}
                data={[
                  { value: 'saved', label: t('bookings.savedAddress'), disabled: customer.addresses.length === 0 },
                  { value: 'pin', label: t('bookings.pinOnMap') },
                ]}
                w="fit-content"
              />
              {locationMode === 'saved' ? (
                <Select
                  label={t('bookings.address')}
                  data={customer.addresses.map((a) => ({
                    value: a.id,
                    label: [a.label, a.street, a.buildingNumber].filter(Boolean).join(' · '),
                  }))}
                  value={addressId}
                  onChange={(v) => {
                    setAddressId(v);
                    clearSlots();
                  }}
                  allowDeselect={false}
                  maw={480}
                />
              ) : (
                <PointPicker
                  value={pin}
                  onChange={(p) => {
                    setPin(p);
                    clearSlots();
                  }}
                  areas={areas.data ?? []}
                  label={localName}
                />
              )}
              <Group grow align="flex-start">
                <DatePickerInput
                  label={t('common.date')}
                  value={date}
                  onChange={(v) => {
                    setDate(v);
                    clearSlots();
                  }}
                  minDate={businessToday()}
                />
                <Textarea
                  label={t('bookings.locationNotes')}
                  value={locationNotes}
                  onChange={(e) => setLocationNotes(e.currentTarget.value)}
                  maxLength={500}
                  autosize
                />
              </Group>
            </Stack>
          </StepCard>

          <StepCard
            n={3}
            title={t('bookings.stepVehicles')}
            done={chosen.length > 0 && chosen.every((v) => items[v.id].packageId && items[v.id].startsAt)}
          >
            <Stack gap="sm">
              {customer.vehicles.map((v) => (
                <VehicleItem
                  key={v.id}
                  vehicle={v}
                  item={items[v.id]}
                  onChange={(changes) => update(v.id, changes)}
                  packages={packages.data ?? []}
                  extras={extras.data ?? []}
                  point={point}
                  date={date}
                />
              ))}
            </Stack>
          </StepCard>

          <StepCard n={4} title={t('bookings.stepExtras')} done={!!quote}>
            <Stack gap="md">
              <Textarea label={t('employees.notes')} value={notes} onChange={(e) => setNotes(e.currentTarget.value)} maxLength={500} autosize />
              <Group align="flex-end">
                <TextInput
                  label={t('bookings.coupon')}
                  description={t('bookings.couponHint')}
                  value={couponCode}
                  onChange={(e) => {
                    setCouponCode(e.currentTarget.value.toUpperCase());
                    setQuote(null);
                  }}
                  dir="ltr"
                  styles={{ input: { fontFamily: 'var(--app-mono)', letterSpacing: '0.04em' } }}
                  w={220}
                />
                <Button
                  variant="default"
                  disabled={!couponCode.trim() || !chosen.some((v) => items[v.id].packageId)}
                  loading={checkCoupon.isPending}
                  onClick={() => checkCoupon.mutate()}
                >
                  {t('bookings.applyCoupon')}
                </Button>
              </Group>
              {quote && quote.discount > 0 && (
                <Alert color="green" variant="light" icon={<IconCheck size={18} />} py="xs">
                  {t('bookings.couponApplied', { amount: formatMoney(quote.discount) })}
                </Alert>
              )}
            </Stack>
          </StepCard>
        </Stack>
      </Grid.Col>

      <Grid.Col span={{ base: 12, lg: 4 }}>
        <Box pos="sticky" top="calc(var(--app-shell-header-offset, 60px) + 16px)">
          <Card>
            <Group gap="sm" mb="md">
              <ThemeIcon variant="light" radius="md" size={32}>
                <IconReceipt size={18} />
              </ThemeIcon>
              <Title order={4}>{t('bookings.summary')}</Title>
            </Group>
            <Stack gap="sm">
              <SummaryRow label={t('bookings.customer')} value={customer.fullName ?? '—'} />
              <SummaryRow
                label={t('bookings.location')}
                value={
                  locationMode === 'saved'
                    ? (address?.label ?? '—')
                    : pin
                      ? t('bookings.pinOnMap')
                      : '—'
                }
              />
              <SummaryRow label={t('common.date')} value={date ? formatDate(date) : '—'} />
              <Divider />
              {chosen.length === 0 && (
                <Text size="sm" c="dimmed">
                  {t('bookings.noVehicleChosen')}
                </Text>
              )}
              {chosen.map((v, i) => (
                <Stack key={v.id} gap={2}>
                  <Group justify="space-between" wrap="nowrap">
                    <Plate value={v.plateNumber} />
                    {priced[i]?.data ? <Money value={priced[i].data!.totalPrice} size="sm" fw={600} /> : <Text size="sm" c="dimmed">—</Text>}
                  </Group>
                  <Text size="xs" c="dimmed">
                    {items[v.id].packageId ? packageName(items[v.id].packageId) : t('bookings.choosePackage')}
                    {items[v.id].extraIds.length > 0 && ` + ${items[v.id].extraIds.length}`}
                    {' · '}
                    <span dir="ltr">{items[v.id].startsAt ? formatTime(items[v.id].startsAt!) : t('bookings.chooseTime')}</span>
                  </Text>
                </Stack>
              ))}
              <Divider />
              {quote && quote.discount > 0 && (
                <Group justify="space-between">
                  <Text size="sm">{t('bookings.discount')}</Text>
                  <Text size="sm" c="green" fw={600} className="tabular">
                    −{formatMoney(quote.discount)}
                  </Text>
                </Group>
              )}
              <Group justify="space-between" align="baseline">
                <Text fw={700}>{t('bookings.total')}</Text>
                {quote ? (
                  <Money value={quote.total} currency={t('common.jod')} fw={700} size="xl" />
                ) : allPriced ? (
                  <Money value={estimate} currency={t('common.jod')} fw={700} size="xl" />
                ) : (
                  <Text c="dimmed">—</Text>
                )}
              </Group>
              <Button size="md" fullWidth disabled={!ready} loading={create.isPending} onClick={() => create.mutate()}>
                {t('bookings.confirmBooking', { count: chosen.length })}
              </Button>
              {!ready && (
                <Text size="xs" c="dimmed" ta="center">
                  {t('bookings.completeSteps')}
                </Text>
              )}
            </Stack>
          </Card>
        </Box>
      </Grid.Col>
    </Grid>
  );
}

function SummaryRow({ label, value }: { label: string; value: ReactNode }) {
  return (
    <Group justify="space-between" wrap="nowrap" gap="sm">
      <Text size="sm" c="dimmed">
        {label}
      </Text>
      <Text size="sm" fw={500} ta="end" lineClamp={1}>
        {value}
      </Text>
    </Group>
  );
}

function VehicleItem({
  vehicle,
  item,
  onChange,
  packages,
  extras,
  point,
  date,
}: {
  vehicle: CustomerVehicle;
  item: Item;
  onChange: (changes: Partial<Item>) => void;
  packages: Package[];
  extras: Extra[];
  point: GeoPoint | null;
  date: string | null;
}) {
  const { t } = useTranslation();
  const localName = useLocalName();
  const categoryId = vehicle.vehicleCategory.id;
  const url = availabilityUrl(item, vehicle, point, date);
  const bookablePackages = packages.filter((p) => p.isActive && p.prices.some((x) => x.vehicleCategoryId === categoryId));
  const bookableExtras = extras.filter((e) => e.isActive && e.prices.some((x) => x.vehicleCategoryId === categoryId));

  const availability = useQuery({
    queryKey: ['availability', url],
    queryFn: () => api.get<Availability>(url!),
    enabled: !!url,
    staleTime: 0,
  });

  return (
    <Card
      withBorder
      shadow="none"
      padding="md"
      style={{
        backgroundColor: item.include ? 'var(--app-surface)' : 'var(--app-surface-muted)',
        borderColor: item.include ? 'var(--mantine-primary-color-light-color)' : undefined,
      }}
    >
      <Checkbox
        checked={item.include}
        onChange={(e) => onChange({ include: e.currentTarget.checked, startsAt: null })}
        label={
          <Group gap="xs">
            <Plate value={vehicle.plateNumber} />
            <Text fw={600} size="sm">
              {vehicle.make.name} {vehicle.model.name} · {vehicle.color.name}
            </Text>
          </Group>
        }
        description={vehicle.vehicleCategory.name}
      />
      {item.include && (
        <Stack gap="sm" mt="sm">
          <Group grow align="flex-start">
            <Select
              label={t('availability.package')}
              data={bookablePackages.map((p) => ({ value: p.id, label: localName(p) }))}
              value={item.packageId}
              onChange={(v) => onChange({ packageId: v, startsAt: null })}
            />
            <MultiSelect
              label={t('availability.extras')}
              data={bookableExtras.map((e) => ({ value: e.id, label: localName(e) }))}
              value={item.extraIds}
              onChange={(v) => onChange({ extraIds: v, startsAt: null })}
              clearable
            />
          </Group>
          {url && availability.isError && <Alert color="red">{availability.error.message}</Alert>}
          {url && availability.data && (
            <div>
              <Text size="sm" c="dimmed" mb={6}>
                {t('availability.summary', {
                  duration: availability.data.durationMinutes,
                  price: formatMoney(availability.data.totalPrice),
                })}
              </Text>
              {availability.data.slots.length === 0 ? (
                <Text size="sm" c="orange">
                  {t('availability.none')}
                </Text>
              ) : (
                <Chip.Group multiple={false} value={item.startsAt} onChange={(v) => onChange({ startsAt: v })}>
                  <Group gap={6}>
                    {availability.data.slots.map((slot) => (
                      <Chip key={slot.startsAt} value={slot.startsAt} size="sm" variant="outline" radius="md">
                        <span dir="ltr">{formatTime(slot.startsAt)}</span>
                      </Chip>
                    ))}
                  </Group>
                </Chip.Group>
              )}
            </div>
          )}
          {!point && <Text size="sm" c="dimmed">{t('bookings.chooseLocation')}</Text>}
        </Stack>
      )}
    </Card>
  );
}
