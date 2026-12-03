import { Alert, Badge, Button, Card, Grid, Group, MultiSelect, Select, Stack, Text, Title } from '@mantine/core';
import { DatePickerInput } from '@mantine/dates';
import { useQuery } from '@tanstack/react-query';
import dayjs from 'dayjs';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { api, query } from '../api/client';
import type { Availability, Extra, GeoPoint, Lookup, Package, ServiceArea } from '../api/types';
import { PointPicker } from '../components/AreaMap';
import { PageHeader } from '../components/common';
import { businessToday, formatMoney, formatTime, useLocalName } from '../lib/format';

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

  return (
    <>
      <PageHeader title={t('availability.title')} />
      <Text c="dimmed" mb="md">
        {t('availability.hint')}
      </Text>
      <Grid>
        <Grid.Col span={{ base: 12, md: 7 }}>
          <Stack gap="xs">
            <Text size="sm">
              {t('availability.pickOnMap')}{' '}
              {point && (
                <Text span c="dimmed" dir="ltr">
                  ({point.latitude.toFixed(5)}, {point.longitude.toFixed(5)})
                </Text>
              )}
            </Text>
            <PointPicker value={point} onChange={setPoint} areas={areas.data ?? []} label={localName} />
          </Stack>
        </Grid.Col>
        <Grid.Col span={{ base: 12, md: 5 }}>
          <Stack>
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
            <Button disabled={!url} onClick={() => (url === submitted ? void result.refetch() : setSubmitted(url))} loading={result.isFetching}>
              {t('availability.check')}
            </Button>

            {result.isError && <Alert color="red">{result.error.message}</Alert>}
            {result.data && (
              <Card withBorder>
                <Group justify="space-between" mb="sm">
                  <Title order={5}>{t('availability.slots')}</Title>
                  <Text size="sm" c="dimmed">
                    {t('availability.summary', {
                      duration: result.data.durationMinutes,
                      price: formatMoney(result.data.totalPrice),
                    })}
                  </Text>
                </Group>
                {result.data.slots.length === 0 ? (
                  <Text c="dimmed" size="sm">
                    {t('availability.none')}
                  </Text>
                ) : (
                  <Group gap="xs">
                    {result.data.slots.map((slot) => (
                      <Badge key={slot.startsAt} size="lg" variant="light" dir="ltr">
                        {formatTime(slot.startsAt)}–{formatTime(slot.endsAt)}
                      </Badge>
                    ))}
                  </Group>
                )}
              </Card>
            )}
          </Stack>
        </Grid.Col>
      </Grid>
    </>
  );
}
