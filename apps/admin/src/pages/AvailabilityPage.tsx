import { Badge, Button, Grid, Group, MultiSelect, Select, SimpleGrid, Stack, Text } from '@mantine/core';
import { IconCalendarOff, IconClockHour4, IconMapPin, IconSearch, IconSparkles } from '@tabler/icons-react';
import { DatePickerInput } from '@mantine/dates';
import { useQuery } from '@tanstack/react-query';
import dayjs from 'dayjs';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { api, query } from '../api/client';
import type { Availability, Extra, GeoPoint, Lookup, Package, ServiceArea } from '../api/types';
import { PointPicker } from '../components/AreaMap';
import { EmptyState, ErrorCard, PageHeader, SectionCard } from '../components/ui';
import { businessToday, formatMoney, formatTime, inBusinessTime, useLocalName } from '../lib/format';

/** Shows exactly what a customer would be offered (calls the public availability endpoint). */
export function AvailabilityPage() {
  const { t } = useTranslation();
  const localName = useLocalName();
  const areas = useQuery({ queryKey: ['/admin/service-areas'], queryFn: () => api.get<ServiceArea[]>('/admin/service-areas') });
  const vehicleCategories = useQuery({
    queryKey: ['/admin/vehicle-categories'],
    queryFn: () => api.get<Lookup[]>('/admin/vehicle-categories'),
  });
  const packages = useQuery({ queryKey: ['/admin/catalog/packages'], queryFn: () => api.get<Package[]>('/admin/catalog/packages') });
  const extras = useQuery({ queryKey: ['/admin/catalog/extras'], queryFn: () => api.get<Extra[]>('/admin/catalog/extras') });

  const [point, setPoint] = useState<GeoPoint | null>(null);
  const [date, setDate] = useState<string | null>(businessToday());
  const [vehicleCategoryId, setVehicleCategoryId] = useState<string | null>(null);
  const [packageId, setPackageId] = useState<string | null>(null);
  const [extraIds, setExtraIds] = useState<string[]>([]);
  const [submitted, setSubmitted] = useState<string | null>(null);

  const bookablePackages = (packages.data ?? []).filter(
    (p) => p.isActive && (!vehicleCategoryId || p.prices.some((x) => x.vehicleCategoryId === vehicleCategoryId)),
  );
  const bookableExtras = (extras.data ?? []).filter(
    (e) => e.isActive && (!vehicleCategoryId || e.prices.some((x) => x.vehicleCategoryId === vehicleCategoryId)),
  );

  const url =
    point && date && vehicleCategoryId && packageId
      ? `/availability${query({
          date: dayjs(date).format('YYYY-MM-DD'),
          latitude: point.latitude,
          longitude: point.longitude,
          vehicleCategoryId,
          packageId,
          extraIds,
        })}`
      : null;

  const result = useQuery({
    queryKey: ['availability', submitted],
    queryFn: () => api.get<Availability>(submitted!),
    enabled: !!submitted,
    staleTime: 0,
  });

  const slots = result.data?.slots ?? [];
  const parts = [
    { key: 'morning', label: t('availability.morning'), test: (h: number) => h < 12 },
    { key: 'afternoon', label: t('availability.afternoon'), test: (h: number) => h >= 12 && h < 17 },
    { key: 'evening', label: t('availability.evening'), test: (h: number) => h >= 17 },
  ].map((p) => ({ ...p, slots: slots.filter((s) => p.test(inBusinessTime(s.startsAt).hour())) }));

  return (
    <>
      <PageHeader title={t('availability.title')} subtitle={t('availability.hint')} />
      <Grid gap="md">
        <Grid.Col span={{ base: 12, md: 7 }}>
          <SectionCard
            title={t('availability.location')}
            description={t('availability.pickOnMap')}
            icon={<IconMapPin size={18} />}
            actions={
              point && (
                <Text size="xs" c="dimmed" dir="ltr" className="tabular">
                  {point.latitude.toFixed(5)}, {point.longitude.toFixed(5)}
                </Text>
              )
            }
          >
            <PointPicker value={point} onChange={setPoint} areas={areas.data ?? []} label={localName} />
          </SectionCard>
        </Grid.Col>
        <Grid.Col span={{ base: 12, md: 5 }}>
          <Stack gap="md">
            <SectionCard title={t('availability.service')} icon={<IconSparkles size={18} />}>
              <Stack gap="sm">
                <DatePickerInput label={t('common.date')} value={date} onChange={setDate} minDate={businessToday()} />
                <Select
                  label={t('catalog.vehicleCategory')}
                  data={(vehicleCategories.data ?? []).filter((c) => c.isActive).map((c) => ({ value: c.id, label: localName(c) }))}
                  value={vehicleCategoryId}
                  onChange={(v) => {
                    setVehicleCategoryId(v);
                    setPackageId(null);
                    setExtraIds([]);
                  }}
                />
                <Select
                  label={t('availability.package')}
                  data={bookablePackages.map((p) => ({ value: p.id, label: localName(p) }))}
                  value={packageId}
                  onChange={setPackageId}
                  disabled={!vehicleCategoryId}
                />
                <MultiSelect
                  label={t('availability.extras')}
                  data={bookableExtras.map((e) => ({ value: e.id, label: localName(e) }))}
                  value={extraIds}
                  onChange={setExtraIds}
                  disabled={!vehicleCategoryId}
                  clearable
                />
                <Button
                  mt="xs"
                  leftSection={<IconSearch size={16} />}
                  disabled={!url}
                  onClick={() => (url === submitted ? void result.refetch() : setSubmitted(url))}
                  loading={result.isFetching}
                >
                  {t('availability.check')}
                </Button>
                {!url && (
                  <Text size="xs" c="dimmed" ta="center">
                    {t('availability.needed')}
                  </Text>
                )}
              </Stack>
            </SectionCard>

            {result.isError && <ErrorCard message={result.error.message} onRetry={() => void result.refetch()} />}
            {result.data && (
              <SectionCard title={t('availability.slots')} icon={<IconClockHour4 size={18} />}>
                <SimpleGrid cols={3} spacing="xs" mb="md">
                  <Fact label={t('availability.slotCount')} value={String(slots.length)} />
                  <Fact label={t('availability.duration')} value={`${result.data.durationMinutes} ${t('common.minutes')}`} />
                  <Fact label={t('availability.price')} value={`${formatMoney(result.data.totalPrice)} ${t('common.jod')}`} />
                </SimpleGrid>
                {slots.length === 0 ? (
                  <EmptyState compact icon={<IconCalendarOff size={20} />} title={t('availability.none')} />
                ) : (
                  <Stack gap="sm">
                    {parts
                      .filter((p) => p.slots.length > 0)
                      .map((p) => (
                        <div key={p.key}>
                          <Text size="xs" c="dimmed" fw={600} mb={6}>
                            {p.label}
                          </Text>
                          <Group gap={6}>
                            {p.slots.map((slot) => (
                              <Badge key={slot.startsAt} size="lg" variant="light" radius="md" style={{ fontVariantNumeric: 'tabular-nums' }}>
                                <span dir="ltr">
                                  {formatTime(slot.startsAt)}–{formatTime(slot.endsAt)}
                                </span>
                              </Badge>
                            ))}
                          </Group>
                        </div>
                      ))}
                  </Stack>
                )}
              </SectionCard>
            )}
          </Stack>
        </Grid.Col>
      </Grid>
    </>
  );
}

function Fact({ label, value }: { label: string; value: string }) {
  return (
    <Stack gap={0} p="xs" style={{ background: 'var(--app-surface-muted)', borderRadius: 'var(--mantine-radius-md)' }}>
      <Text size="xs" c="dimmed">
        {label}
      </Text>
      <Text fw={700} size="sm" className="tabular">
        {value}
      </Text>
    </Stack>
  );
}
