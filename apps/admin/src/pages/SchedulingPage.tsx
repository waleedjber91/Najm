import { ActionIcon, Button, Card, Grid, Group, Modal, NumberInput, Stack, Switch, Table, Text, TextInput, Title } from '@mantine/core';
import { DatePickerInput, TimeInput } from '@mantine/dates';
import { useForm } from '@mantine/form';
import { IconPlus, IconTrash } from '@tabler/icons-react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { api } from '../api/client';
import { daysOfWeek, type Closure, type SchedulingSettings, type ServiceSettings } from '../api/types';
import { PageHeader, QueryState } from '../components/common';
import { confirmAction, notifyError, notifySaved } from '../lib/feedback';
import { businessToday, formatDate } from '../lib/format';

const settingsEndpoint = '/admin/scheduling/settings';
const closuresEndpoint = '/admin/scheduling/closures';
const serviceEndpoint = '/admin/service-settings';

export function SchedulingPage() {
  const { t } = useTranslation();
  const settings = useQuery({ queryKey: [settingsEndpoint], queryFn: () => api.get<SchedulingSettings>(settingsEndpoint) });
  const service = useQuery({ queryKey: [serviceEndpoint], queryFn: () => api.get<ServiceSettings>(serviceEndpoint) });

  return (
    <>
      <PageHeader title={t('nav.scheduling')} />
      <Grid>
        <Grid.Col span={{ base: 12, lg: 8 }}>
          <QueryState query={settings}>{(data) => <SettingsForm initial={data} />}</QueryState>
        </Grid.Col>
        <Grid.Col span={{ base: 12, lg: 4 }}>
          <Stack>
            <Closures />
            <QueryState query={service}>{(data) => <VisitRulesForm initial={data} />}</QueryState>
          </Stack>
        </Grid.Col>
      </Grid>
    </>
  );
}

function SettingsForm({ initial }: { initial: SchedulingSettings }) {
  const { t } = useTranslation();
  const queryClient = useQueryClient();
  const form = useForm<SchedulingSettings>({
    initialValues: {
      ...initial,
      // Always show the week in a fixed order.
      weeklyHours: daysOfWeek.map(
        (day) => initial.weeklyHours.find((h) => h.day === day) ?? { day, isOpen: false, opensAt: '10:00', closesAt: '20:00' },
      ),
    },
  });

  const save = useMutation({
    mutationFn: (values: SchedulingSettings) => api.put<SchedulingSettings>(settingsEndpoint, values),
    onSuccess: async (saved) => {
      queryClient.setQueryData([settingsEndpoint], saved);
      notifySaved();
    },
    onError: notifyError,
  });

  const number = (field: keyof SchedulingSettings, label: string, props: Record<string, unknown> = {}) => (
    <NumberInput label={label} min={0} {...props} {...form.getInputProps(field)} />
  );

  return (
    <form onSubmit={form.onSubmit((values) => save.mutate(values))}>
      <Stack>
        <Card withBorder>
          <Title order={4} mb="sm">
            {t('scheduling.hours')}
          </Title>
          <Table>
            <Table.Thead>
              <Table.Tr>
                <Table.Th>{t('scheduling.day')}</Table.Th>
                <Table.Th>{t('scheduling.open')}</Table.Th>
                <Table.Th>{t('scheduling.opensAt')}</Table.Th>
                <Table.Th>{t('scheduling.closesAt')}</Table.Th>
              </Table.Tr>
            </Table.Thead>
            <Table.Tbody>
              {form.values.weeklyHours.map((hours, index) => (
                <Table.Tr key={hours.day}>
                  <Table.Td>{t(`days.${hours.day}`)}</Table.Td>
                  <Table.Td>
                    <Switch {...form.getInputProps(`weeklyHours.${index}.isOpen`, { type: 'checkbox' })} />
                  </Table.Td>
                  <Table.Td>
                    <TimeInput disabled={!hours.isOpen} {...form.getInputProps(`weeklyHours.${index}.opensAt`)} />
                  </Table.Td>
                  <Table.Td>
                    <TimeInput disabled={!hours.isOpen} {...form.getInputProps(`weeklyHours.${index}.closesAt`)} />
                  </Table.Td>
                </Table.Tr>
              ))}
            </Table.Tbody>
          </Table>
        </Card>

        <Card withBorder>
          <Title order={4} mb="sm">
            {t('scheduling.slots')}
          </Title>
          <Grid>
            <Grid.Col span={{ base: 12, sm: 4 }}>
              {number('slotIntervalMinutes', t('scheduling.slotInterval'), { description: t('scheduling.slotIntervalHint'), min: 5, step: 15 })}
            </Grid.Col>
            <Grid.Col span={{ base: 12, sm: 4 }}>{number('minimumLeadTimeMinutes', t('scheduling.leadTime'), { step: 15 })}</Grid.Col>
            <Grid.Col span={{ base: 12, sm: 4 }}>{number('bookingHorizonDays', t('scheduling.horizon'), { min: 1 })}</Grid.Col>
            <Grid.Col span={{ base: 12, sm: 4 }}>
              {number('customerChangeCutoffMinutes', t('scheduling.cutoff'), { description: t('scheduling.cutoffHint'), max: 2880, step: 30 })}
            </Grid.Col>
          </Grid>
        </Card>

        <Card withBorder>
          <Title order={4} mb="sm">
            {t('scheduling.travel')}
          </Title>
          <Grid>
            <Grid.Col span={{ base: 12, sm: 4 }}>{number('bufferMinutes', t('scheduling.buffer'))}</Grid.Col>
            <Grid.Col span={{ base: 12, sm: 4 }}>{number('averageSpeedKmh', t('scheduling.speed'), { min: 1, decimalScale: 1 })}</Grid.Col>
            <Grid.Col span={{ base: 12, sm: 4 }}>
              {number('roadDistanceFactor', t('scheduling.roadFactor'), {
                description: t('scheduling.roadFactorHint'),
                min: 1,
                step: 0.1,
                decimalScale: 2,
              })}
            </Grid.Col>
            <Grid.Col span={{ base: 12, sm: 4 }}>{number('minimumTravelMinutes', t('scheduling.minTravel'))}</Grid.Col>
            <Grid.Col span={{ base: 12, sm: 8 }}>
              {number('maximumTravelMinutes', t('scheduling.maxTravel'), { description: t('scheduling.maxTravelHint') })}
            </Grid.Col>
          </Grid>
        </Card>

        <Group justify="flex-end">
          <Button variant="default" onClick={() => form.reset()} disabled={!form.isDirty()}>
            {t('common.cancel')}
          </Button>
          <Button type="submit" loading={save.isPending}>
            {t('common.save')}
          </Button>
        </Group>
      </Stack>
    </form>
  );
}

function Closures() {
  const { t } = useTranslation();
  const queryClient = useQueryClient();
  const closures = useQuery({ queryKey: [closuresEndpoint], queryFn: () => api.get<Closure[]>(closuresEndpoint) });
  const [adding, setAdding] = useState(false);

  const remove = useMutation({
    mutationFn: (closure: Closure) => api.delete(`${closuresEndpoint}/${closure.id}`),
    onSuccess: async () => {
      await queryClient.invalidateQueries({ queryKey: [closuresEndpoint] });
      notifySaved();
    },
    onError: notifyError,
  });

  return (
    <Card withBorder>
      <Group justify="space-between" mb="sm">
        <Title order={4}>{t('scheduling.closures')}</Title>
        <Button size="xs" leftSection={<IconPlus size={14} />} onClick={() => setAdding(true)}>
          {t('scheduling.addClosure')}
        </Button>
      </Group>
      <QueryState query={closures}>
        {(data) =>
          data.length === 0 ? (
            <Text c="dimmed" size="sm">
              {t('scheduling.noClosures')}
            </Text>
          ) : (
            <Stack gap="xs">
              {data.map((closure) => (
                <Group key={closure.id} justify="space-between" wrap="nowrap">
                  <div>
                    <Text size="sm" fw={500}>
                      {closure.reason}
                    </Text>
                    <Text size="xs" c="dimmed">
                      {formatDate(closure.startDate)}
                      {closure.endDate !== closure.startDate && ` – ${formatDate(closure.endDate)}`}
                    </Text>
                  </div>
                  <ActionIcon
                    variant="subtle"
                    color="red"
                    aria-label={t('common.delete')}
                    onClick={() => confirmAction(t('scheduling.deleteClosureConfirm'), () => remove.mutate(closure))}
                  >
                    <IconTrash size={16} />
                  </ActionIcon>
                </Group>
              ))}
            </Stack>
          )
        }
      </QueryState>
      {adding && <ClosureForm onClose={() => setAdding(false)} />}
    </Card>
  );
}

function ClosureForm({ onClose }: { onClose: () => void }) {
  const { t } = useTranslation();
  const queryClient = useQueryClient();
  const [range, setRange] = useState<[string | null, string | null]>([businessToday(), null]);
  const [reason, setReason] = useState('');

  const save = useMutation({
    mutationFn: () => api.post(closuresEndpoint, { startDate: range[0], endDate: range[1] ?? range[0], reason }),
    onSuccess: async () => {
      await queryClient.invalidateQueries({ queryKey: [closuresEndpoint] });
      notifySaved();
      onClose();
    },
    onError: notifyError,
  });

  return (
    <Modal opened onClose={onClose} title={t('scheduling.addClosure')}>
      <form
        onSubmit={(e) => {
          e.preventDefault();
          save.mutate();
        }}
      >
        <Stack>
          <DatePickerInput
            type="range"
            allowSingleDateInRange
            label={`${t('scheduling.startDate')} – ${t('scheduling.endDate')}`}
            value={range}
            onChange={setRange}
            minDate={businessToday()}
            required
          />
          <TextInput label={t('scheduling.reason')} value={reason} onChange={(e) => setReason(e.currentTarget.value)} maxLength={200} required />
          <Group justify="flex-end">
            <Button variant="default" onClick={onClose}>
              {t('common.cancel')}
            </Button>
            <Button type="submit" loading={save.isPending} disabled={!range[0] || !reason.trim()}>
              {t('common.save')}
            </Button>
          </Group>
        </Stack>
      </form>
    </Modal>
  );
}

/** Rules for the employee's visit: GPS check, photo evidence and timing. */
function VisitRulesForm({ initial }: { initial: ServiceSettings }) {
  const { t } = useTranslation();
  const queryClient = useQueryClient();
  const form = useForm<ServiceSettings>({ initialValues: initial });
  const save = useMutation({
    mutationFn: (values: ServiceSettings) => api.put<ServiceSettings>(serviceEndpoint, values),
    onSuccess: (saved) => {
      queryClient.setQueryData([serviceEndpoint], saved);
      form.resetDirty(saved);
      notifySaved();
    },
    onError: notifyError,
  });
  const number = (field: keyof ServiceSettings, label: string, props: Record<string, unknown> = {}) => (
    <NumberInput label={label} min={0} {...props} {...form.getInputProps(field)} />
  );

  return (
    <Card withBorder>
      <form onSubmit={form.onSubmit((values) => save.mutate(values))}>
        <Title order={4} mb="xs">
          {t('visitRules.title')}
        </Title>
        <Text size="sm" c="dimmed" mb="sm">
          {t('visitRules.hint')}
        </Text>
        <Stack gap="xs">
          {number('arrivalRadiusMeters', t('visitRules.radius'), { min: 20, max: 2000, step: 10 })}
          {number('maxGpsAccuracyMeters', t('visitRules.accuracy'), { min: 5, max: 500 })}
          <Group grow>
            {number('minBeforePhotos', t('visitRules.minBefore'), { max: 10 })}
            {number('minAfterPhotos', t('visitRules.minAfter'), { max: 10 })}
          </Group>
          <Group grow>
            {number('maxPhotosPerKind', t('visitRules.maxPhotos'), { min: 1, max: 20 })}
            {number('maxPhotoSizeMb', t('visitRules.maxSize'), { min: 1, max: 25 })}
          </Group>
          {number('onTheWayLeadMinutes', t('visitRules.lead'), { max: 720, step: 15, description: t('visitRules.leadHint') })}
          {number('contactVisibleBeforeMinutes', t('visitRules.contact'), { max: 1440, step: 15, description: t('visitRules.contactHint') })}
          <Group justify="flex-end" mt="xs">
            <Button type="submit" loading={save.isPending} disabled={!form.isDirty()}>
              {t('common.save')}
            </Button>
          </Group>
        </Stack>
      </form>
    </Card>
  );
}
