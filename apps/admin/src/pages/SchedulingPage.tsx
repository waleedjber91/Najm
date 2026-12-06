import { ActionIcon, Box, Button, Card, Grid, Group, Modal, NumberInput, Stack, Switch, Text, TextInput } from '@mantine/core';
import { DatePickerInput, TimeInput } from '@mantine/dates';
import { useForm } from '@mantine/form';
import { IconCalendarOff, IconCalendarTime, IconClockHour4, IconPlus, IconRoute, IconShieldCheck, IconTrash } from '@tabler/icons-react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { api } from '../api/client';
import { daysOfWeek, type Closure, type SchedulingSettings, type ServiceSettings } from '../api/types';
import { EmptyState, PageHeader, QueryState, SectionCard } from '../components/ui';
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
      <PageHeader title={t('nav.scheduling')} subtitle={t('scheduling.subtitle')} />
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
        <SectionCard title={t('scheduling.hours')} icon={<IconClockHour4 size={18} />}>
          <Stack gap={0}>
            {form.values.weeklyHours.map((hours, index) => (
              <Group
                key={hours.day}
                gap="md"
                wrap="wrap"
                py="xs"
                style={{ borderTop: index === 0 ? undefined : '1px solid var(--app-border)' }}
              >
                <Group gap="sm" w={170} wrap="nowrap">
                  <Switch
                    aria-label={`${t(`days.${hours.day}`)}: ${t('scheduling.open')}`}
                    {...form.getInputProps(`weeklyHours.${index}.isOpen`, { type: 'checkbox' })}
                  />
                  <Text fw={500} size="sm">
                    {t(`days.${hours.day}`)}
                  </Text>
                </Group>
                {hours.isOpen ? (
                  <Group gap="xs" wrap="nowrap">
                    <TimeInput aria-label={t('scheduling.opensAt')} w={110} {...form.getInputProps(`weeklyHours.${index}.opensAt`)} />
                    <Text c="dimmed">–</Text>
                    <TimeInput aria-label={t('scheduling.closesAt')} w={110} {...form.getInputProps(`weeklyHours.${index}.closesAt`)} />
                  </Group>
                ) : (
                  <Text size="sm" c="dimmed" w={244}>
                    {t('scheduling.closed')}
                  </Text>
                )}
                <HoursBar open={hours.isOpen} from={hours.opensAt} to={hours.closesAt} />
              </Group>
            ))}
          </Stack>
        </SectionCard>

        <SectionCard title={t('scheduling.slots')} icon={<IconCalendarTime size={18} />}>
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
        </SectionCard>

        <SectionCard title={t('scheduling.travel')} icon={<IconRoute size={18} />}>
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
        </SectionCard>

        <SaveBar dirty={form.isDirty()} saving={save.isPending} onReset={() => form.reset()} />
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
    <SectionCard
      title={t('scheduling.closures')}
      icon={<IconCalendarOff size={18} />}
      actions={
        <Button size="xs" variant="light" leftSection={<IconPlus size={14} />} onClick={() => setAdding(true)}>
          {t('scheduling.addClosure')}
        </Button>
      }
    >
      <QueryState query={closures}>
        {(data) =>
          data.length === 0 ? (
            <EmptyState compact icon={<IconCalendarOff size={20} />} title={t('scheduling.noClosures')} />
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
    </SectionCard>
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
    <SectionCard title={t('visitRules.title')} description={t('visitRules.hint')} icon={<IconShieldCheck size={18} />}>
      <form onSubmit={form.onSubmit((values) => save.mutate(values))}>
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
    </SectionCard>
  );
}

const minutesOf = (time: string) => {
  const [h, m] = time.split(':').map(Number);
  return (h || 0) * 60 + (m || 0);
};

/** The open hours of a day on a 24-hour track (a picture of the times next to it). */
function HoursBar({ open, from, to }: { open: boolean; from: string; to: string }) {
  const start = minutesOf(from);
  const end = minutesOf(to) <= start ? 24 * 60 : minutesOf(to);
  return (
    <Box
      aria-hidden
      style={{ flex: '1 1 160px', minWidth: 120, height: 8, borderRadius: 8, background: 'var(--app-surface-muted)', position: 'relative', overflow: 'hidden' }}
    >
      {open && (
        <Box
          style={{
            position: 'absolute',
            insetBlock: 0,
            insetInlineStart: `${(start / 1440) * 100}%`,
            width: `${((end - start) / 1440) * 100}%`,
            borderRadius: 8,
            background: 'var(--mantine-primary-color-filled)',
          }}
        />
      )}
    </Box>
  );
}

/** Save / discard, stuck to the bottom of the screen while there are unsaved changes. */
function SaveBar({ dirty, saving, onReset }: { dirty: boolean; saving: boolean; onReset: () => void }) {
  const { t } = useTranslation();
  return (
    <Card
      padding="sm"
      shadow={dirty ? 'lg' : 'xs'}
      style={dirty ? { position: 'sticky', bottom: 16, zIndex: 5, borderColor: 'var(--mantine-primary-color-light-color)' } : undefined}
    >
      <Group justify="space-between">
        <Text size="sm" c={dirty ? undefined : 'dimmed'} fw={dirty ? 600 : 400}>
          {dirty ? t('common.unsavedChanges') : t('common.allSaved')}
        </Text>
        <Group gap="xs">
          <Button variant="default" onClick={onReset} disabled={!dirty}>
            {t('common.cancel')}
          </Button>
          <Button type="submit" loading={saving} disabled={!dirty}>
            {t('common.save')}
          </Button>
        </Group>
      </Group>
    </Card>
  );
}
