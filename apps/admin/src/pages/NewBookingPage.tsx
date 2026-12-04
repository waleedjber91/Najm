import {
  Alert,
  Anchor,
  Button,
  Card,
  Checkbox,
  Chip,
  Grid,
  Group,
  MultiSelect,
  SegmentedControl,
  Select,
  Stack,
  Text,
  TextInput,
  Textarea,
  Title,
} from '@mantine/core';
import { DatePickerInput } from '@mantine/dates';
import { useDebouncedValue } from '@mantine/hooks';
import { useMutation, useQuery } from '@tanstack/react-query';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Link, useNavigate, useSearchParams } from 'react-router';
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
import { PageHeader, QueryState } from '../components/common';
import { notifyError, notifySaved } from '../lib/feedback';
import { businessToday, formatMoney, formatTime, useLocalName } from '../lib/format';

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

  return (
    <>
      <Anchor component={Link} to="/bookings" size="sm">
        ← {t('bookings.back')}
      </Anchor>
      <PageHeader title={t('bookings.new')} />
      <Card withBorder mb="md">
        <Select
          label={t('bookings.customer')}
          placeholder={t('customers.searchHint')}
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
      </Card>
      {customerId && (
        <QueryState query={customer}>{(c) => <BookingForm key={c.id} customer={c} />}</QueryState>
      )}
    </>
  );
}

function BookingForm({ customer }: { customer: CustomerDetail }) {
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

  if (customer.vehicles.length === 0) {
    return <Alert color="orange">{t('bookings.noVehicles')}</Alert>;
  }

  return (
    <Stack>
      <Group>
        <Title order={4}>{customer.fullName ?? '—'}</Title>
        <Text c="dimmed" dir="ltr">
          {customer.mobile}
        </Text>
      </Group>

      <Grid>
        <Grid.Col span={{ base: 12, md: 6 }}>
          <Card withBorder h="100%">
            <Title order={5} mb="sm">
              {t('bookings.location')}
            </Title>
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
                />
              ) : (
                <PointPicker
                  value={pin}
                  onChange={(p) => {
                    setPin(p);
                    clearSlots();
                  }}
                  areas={areas.data ?? []} label={localName} />
              )}
              <Textarea
                label={t('bookings.locationNotes')}
                value={locationNotes}
                onChange={(e) => setLocationNotes(e.currentTarget.value)}
                maxLength={500}
                autosize
              />
              <DatePickerInput
                label={t('common.date')}
                value={date}
                onChange={(v) => {
                  setDate(v);
                  clearSlots();
                }}
                minDate={businessToday()}
              />
            </Stack>
          </Card>
        </Grid.Col>
        <Grid.Col span={{ base: 12, md: 6 }}>
          <Stack>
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
        </Grid.Col>
      </Grid>

      <Card withBorder>
        <Textarea label={t('employees.notes')} value={notes} onChange={(e) => setNotes(e.currentTarget.value)} maxLength={500} autosize />
        <Group align="flex-end" mt="md">
          <TextInput
            label={t('bookings.coupon')}
            description={t('bookings.couponHint')}
            value={couponCode}
            onChange={(e) => {
              setCouponCode(e.currentTarget.value.toUpperCase());
              setQuote(null);
            }}
            dir="ltr"
            ff="monospace"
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
          {quote && quote.discount > 0 && (
            <Text c="green" fw={600}>
              {t('bookings.couponApplied', { amount: formatMoney(quote.discount) })} · {t('bookings.total')}: {formatMoney(quote.total)}{' '}
              {t('common.jod')}
            </Text>
          )}
        </Group>
        <Group justify="flex-end" mt="md">
          <Button disabled={!ready} loading={create.isPending} onClick={() => create.mutate()}>
            {t('bookings.confirmBooking', { count: chosen.length })}
          </Button>
        </Group>
      </Card>
    </Stack>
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
  const bookablePackages = packages.filter((p) => p.isActive && p.prices.some((x) => x.vehicleCategoryId === categoryId));
  const bookableExtras = extras.filter((e) => e.isActive && e.prices.some((x) => x.vehicleCategoryId === categoryId));

  const url =
    item.include && item.packageId && point && date
      ? `/availability${query({
          date,
          latitude: point.latitude,
          longitude: point.longitude,
          vehicleCategoryId: categoryId,
          packageId: item.packageId,
          extraIds: item.extraIds,
        })}`
      : null;
  const availability = useQuery({
    queryKey: ['availability', url],
    queryFn: () => api.get<Availability>(url!),
    enabled: !!url,
    staleTime: 0,
  });

  return (
    <Card withBorder>
      <Checkbox
        checked={item.include}
        onChange={(e) => onChange({ include: e.currentTarget.checked, startsAt: null })}
        label={
          <Text fw={600}>
            <span dir="ltr" style={{ fontFamily: 'monospace' }}>
              {vehicle.plateNumber}
            </span>{' '}
            · {vehicle.make.name} {vehicle.model.name} · {vehicle.color.name}
          </Text>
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
                      <Chip key={slot.startsAt} value={slot.startsAt} size="sm">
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
