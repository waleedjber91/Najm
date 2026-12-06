import {
  Badge,
  Box,
  Button,
  Card,
  Checkbox,
  Code,
  Group,
  Modal,
  NumberInput,
  Paper,
  Select,
  SimpleGrid,
  Stack,
  Tabs,
  Text,
  TextInput,
  Textarea,
  ThemeIcon,
  Title,
  Tooltip,
} from '@mantine/core';
import { useForm } from '@mantine/form';
import {
  IconAlarm,
  IconBell,
  IconBrandWhatsapp,
  IconCircleCheck,
  IconCircleDashed,
  IconDeviceMobile,
  IconMessage,
  IconMessage2,
  IconPencil,
  IconPlugConnected,
  IconRefresh,
  IconRestore,
  IconSend,
  IconUser,
  IconUserCog,
} from '@tabler/icons-react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { api, query } from '../api/client';
import type {
  Delivery,
  DeliveryPage,
  DeliveryStatus,
  NotificationChannel,
  NotificationSettings,
  NotificationTemplate,
  NotificationTemplateBody,
} from '../api/types';
import {
  DataTable,
  EmptyState,
  ErrorCard,
  FilterBar,
  LoadingSkeleton,
  PageHeader,
  SectionCard,
  type ActiveFilter,
  type Column,
} from '../components/ui';
import { useBranding } from '../lib/branding';
import { confirmAction, notifyError, notifySaved } from '../lib/feedback';
import { formatDateTime } from '../lib/format';

const templatesUrl = '/admin/notification-templates';
const settingsUrl = '/admin/notification-settings';

const statusColor: Record<DeliveryStatus, string> = { Pending: 'blue', Sent: 'green', Failed: 'red', Skipped: 'gray' };

/** Message texts per event, the delivery log, reminder times and which providers are configured. */
export function NotificationsPage() {
  const { t } = useTranslation();
  return (
    <>
      <PageHeader title={t('navEngagement.notifications')} subtitle={t('notifications.subtitle')} />
      <Tabs defaultValue="templates" keepMounted={false} variant="pills">
        <Tabs.List mb="md">
          <Tabs.Tab value="templates" leftSection={<IconMessage size={16} />}>
            {t('notifications.templates')}
          </Tabs.Tab>
          <Tabs.Tab value="deliveries" leftSection={<IconSend size={16} />}>
            {t('notifications.deliveries')}
          </Tabs.Tab>
          <Tabs.Tab value="settings" leftSection={<IconAlarm size={16} />}>
            {t('notifications.settings')}
          </Tabs.Tab>
        </Tabs.List>
        <Tabs.Panel value="templates">
          <Templates />
        </Tabs.Panel>
        <Tabs.Panel value="deliveries">
          <Deliveries />
        </Tabs.Panel>
        <Tabs.Panel value="settings">
          <Settings />
        </Tabs.Panel>
      </Tabs>
    </>
  );
}

function useEventLabel() {
  const { t, i18n } = useTranslation();
  return (event: string) => (i18n.exists(`notifications.events.${event}`) ? t(`notifications.events.${event}`) : event);
}

const channelIcons = { inApp: IconBell, push: IconDeviceMobile, whatsApp: IconBrandWhatsapp, sms: IconMessage2 } as const;

/** Which channels a message goes out on, as icons (each named for screen readers and in a tooltip). */
function ChannelIcons({ template }: { template: NotificationTemplate }) {
  const { t } = useTranslation();
  return (
    <Group gap={4}>
      {(Object.keys(channelIcons) as (keyof typeof channelIcons)[]).map((key) => {
        const Icon = channelIcons[key];
        const on = template[key];
        const label = `${t(`notifications.${key}`)}: ${on ? t('common.yes') : t('common.no')}`;
        return (
          <Tooltip key={key} label={label}>
            <ThemeIcon
              variant={on ? 'light' : 'transparent'}
              color={on ? undefined : 'gray'}
              size={26}
              radius="md"
              aria-label={label}
              role="img"
              style={on ? undefined : { opacity: 0.45 }}
            >
              <Icon size={15} />
            </ThemeIcon>
          </Tooltip>
        );
      })}
    </Group>
  );
}

/** Message text with its {placeholders} marked. */
function WithPlaceholders({ text }: { text: string }) {
  return (
    <>
      {text.split(/(\{[a-zA-Z_]+\})/).map((part, i) =>
        /^\{[a-zA-Z_]+\}$/.test(part) ? (
          <Text key={i} span ff="var(--app-mono)" fz="0.9em" c="var(--mantine-primary-color-filled)" fw={600}>
            {part}
          </Text>
        ) : (
          part
        ),
      )}
    </>
  );
}

function Templates() {
  const { t, i18n } = useTranslation();
  const eventLabel = useEventLabel();
  const templates = useQuery({ queryKey: [templatesUrl], queryFn: () => api.get<NotificationTemplate[]>(templatesUrl) });
  const settings = useQuery({ queryKey: [settingsUrl], queryFn: () => api.get<NotificationSettings>(settingsUrl) });
  const [editing, setEditing] = useState<NotificationTemplate | null>(null);
  const lang = i18n.language === 'ar' ? 'ar' : 'en';

  if (templates.isError) return <ErrorCard message={templates.error.message} onRetry={() => void templates.refetch()} />;
  if (!templates.data) return <LoadingSkeleton kind="cards" />;

  return (
    <>
      <Text c="dimmed" size="sm" mb="md">
        {t('notifications.templatesHint')}
      </Text>
      {(['Customer', 'Employee'] as const).map((audience) => {
        const items = templates.data.filter((x) => x.audience === audience);
        if (items.length === 0) return null;
        return (
          <Box key={audience} mb="xl">
            <Group gap="xs" mb="sm">
              <ThemeIcon variant="light" color={audience === 'Employee' ? 'grape' : 'blue'} radius="md">
                {audience === 'Employee' ? <IconUserCog size={16} /> : <IconUser size={16} />}
              </ThemeIcon>
              <Title order={4}>{t(`notifications.to${audience}`)}</Title>
              <Badge variant="default" size="sm">
                {items.length}
              </Badge>
            </Group>
            <SimpleGrid cols={{ base: 1, sm: 2, xl: 3 }} spacing="md">
              {items.map((template) => (
                <Card key={template.event} p="md" className="hoverable" style={{ display: 'flex', flexDirection: 'column' }}>
                  <Group justify="space-between" wrap="nowrap" mb={6} align="flex-start">
                    <Text fw={700} size="sm">
                      {eventLabel(template.event)}
                    </Text>
                    {template.isCustomized && (
                      <Badge size="xs" color="orange" variant="light">
                        {t('notifications.customized')}
                      </Badge>
                    )}
                  </Group>
                  <Paper bg="var(--app-surface-muted)" p="sm" radius="md" mb="sm" style={{ flex: 1 }}>
                    <Text size="sm" fw={600} lineClamp={1}>
                      <WithPlaceholders text={template.title[lang]} />
                    </Text>
                    <Text size="sm" c="dimmed" lineClamp={3}>
                      <WithPlaceholders text={template.body[lang]} />
                    </Text>
                  </Paper>
                  <Group justify="space-between" wrap="nowrap">
                    <ChannelIcons template={template} />
                    <Button
                      size="xs"
                      variant="subtle"
                      leftSection={<IconPencil size={14} />}
                      onClick={() => setEditing(template)}
                      aria-label={`${t('common.edit')}: ${eventLabel(template.event)}`}
                    >
                      {t('common.edit')}
                    </Button>
                  </Group>
                </Card>
              ))}
            </SimpleGrid>
          </Box>
        );
      })}
      {editing && <TemplateForm template={editing} channels={settings.data?.channels} onClose={() => setEditing(null)} />}
    </>
  );
}

function TemplateForm({
  template,
  channels,
  onClose,
}: {
  template: NotificationTemplate;
  channels: NotificationSettings['channels'] | undefined;
  onClose: () => void;
}) {
  const { t } = useTranslation();
  const eventLabel = useEventLabel();
  const queryClient = useQueryClient();
  const form = useForm<NotificationTemplateBody>({
    initialValues: {
      title: template.title,
      body: template.body,
      inApp: template.inApp,
      push: template.push,
      whatsApp: template.whatsApp,
      sms: template.sms,
    },
  });

  const done = async () => {
    await queryClient.invalidateQueries({ queryKey: [templatesUrl] });
    notifySaved();
    onClose();
  };
  const save = useMutation({
    mutationFn: (values: NotificationTemplateBody) => api.put(`${templatesUrl}/${template.event}`, values),
    onSuccess: done,
    onError: notifyError,
  });
  const reset = useMutation({
    mutationFn: () => api.delete(`${templatesUrl}/${template.event}`),
    onSuccess: done,
    onError: notifyError,
  });

  const channel = (key: 'inApp' | 'push' | 'whatsApp' | 'sms') => {
    const Icon = channelIcons[key];
    const missing = key !== 'inApp' && channels && !channels[key];
    return (
      <Checkbox.Card
        key={key}
        radius="md"
        p="sm"
        checked={form.values[key]}
        onChange={(checked) => form.setFieldValue(key, checked)}
        style={{ flex: '1 1 140px' }}
      >
        <Group gap="xs" wrap="nowrap">
          <Checkbox.Indicator />
          <Icon size={18} aria-hidden />
          <div>
            <Text size="sm" fw={500}>
              {t(`notifications.${key}`)}
            </Text>
            {missing && (
              <Text size="xs" c="orange">
                {t('notifications.notConfigured')}
              </Text>
            )}
          </div>
        </Group>
      </Checkbox.Card>
    );
  };

  return (
    <Modal opened onClose={onClose} title={<Text fw={700}>{eventLabel(template.event)}</Text>} size="72rem">
      <form onSubmit={form.onSubmit((values) => save.mutate(values))}>
        <Stack>
          <Group gap={6}>
            <Text size="sm" c="dimmed">
              {t('notifications.placeholders')}:
            </Text>
            {template.placeholders.map((p) => (
              <Code key={p} dir="ltr">{`{${p}}`}</Code>
            ))}
          </Group>
          <SimpleGrid cols={{ base: 1, md: 2 }} spacing="lg">
            {(['ar', 'en'] as const).map((l) => (
              <Stack key={l} gap="sm">
                <Badge variant="default" size="lg" radius="sm" w="fit-content">
                  {l === 'ar' ? 'العربية' : 'English'}
                </Badge>
                <TextInput
                  label={t(l === 'ar' ? 'notifications.titleAr' : 'notifications.titleEn')}
                  dir={l === 'ar' ? 'rtl' : 'ltr'}
                  required
                  maxLength={100}
                  {...form.getInputProps(`title.${l}`)}
                  rightSection={<Counter value={form.values.title[l]} max={100} />}
                  rightSectionWidth={64}
                />
                <Textarea
                  label={t(l === 'ar' ? 'notifications.bodyAr' : 'notifications.bodyEn')}
                  dir={l === 'ar' ? 'rtl' : 'ltr'}
                  required
                  autosize
                  minRows={3}
                  maxLength={500}
                  {...form.getInputProps(`body.${l}`)}
                  description={<Counter value={form.values.body[l]} max={500} />}
                  inputWrapperOrder={['label', 'input', 'description', 'error']}
                />
                <PhonePreview title={form.values.title[l]} body={form.values.body[l]} dir={l === 'ar' ? 'rtl' : 'ltr'} />
              </Stack>
            ))}
          </SimpleGrid>
          <Stack gap="xs">
            <Text size="sm" fw={600}>
              {t('notifications.channels')}
            </Text>
            <Group gap="sm">{(['inApp', 'push', 'whatsApp', 'sms'] as const).map(channel)}</Group>
          </Stack>
          <Group justify="space-between">
            <Button
              variant="subtle"
              color="orange"
              leftSection={<IconRestore size={16} />}
              disabled={!template.isCustomized}
              loading={reset.isPending}
              onClick={() => confirmAction(t('notifications.resetConfirm'), () => reset.mutate(), false)}
            >
              {t('notifications.reset')}
            </Button>
            <Group>
              <Button variant="default" onClick={onClose}>
                {t('common.cancel')}
              </Button>
              <Button type="submit" loading={save.isPending}>
                {t('common.save')}
              </Button>
            </Group>
          </Group>
        </Stack>
      </form>
    </Modal>
  );
}

function Counter({ value, max }: { value: string; max: number }) {
  return (
    <Text size="xs" c={value.length > max * 0.9 ? 'orange' : 'dimmed'} className="tabular" dir="ltr">
      {value.length}/{max}
    </Text>
  );
}

/** How the message looks as a phone notification. */
function PhonePreview({ title, body, dir }: { title: string; body: string; dir: 'rtl' | 'ltr' }) {
  const { t } = useTranslation();
  const { appName } = useBranding();
  const app = dir === 'rtl' ? appName.ar : appName.en;
  return (
    <Box p="sm" bg="var(--app-surface-muted)" style={{ borderRadius: 'var(--mantine-radius-lg)' }}>
      <Text size="xs" c="dimmed" mb={6}>
        {t('notifications.preview')}
      </Text>
      <Paper p="sm" radius="lg" shadow="xs" withBorder dir={dir}>
        <Group gap={8} wrap="nowrap" align="flex-start">
          <ThemeIcon radius="md" size={34} style={{ flex: 'none' }}>
            <IconBell size={18} />
          </ThemeIcon>
          <div style={{ minWidth: 0, flex: 1 }}>
            <Group justify="space-between" gap="xs" wrap="nowrap">
              <Text size="xs" c="dimmed" truncate>
                {app}
              </Text>
              <Text size="xs" c="dimmed">
                {t('notifications.now', { lng: dir === 'rtl' ? 'ar' : 'en' })}
              </Text>
            </Group>
            <Text size="sm" fw={600} lineClamp={1}>
              <WithPlaceholders text={title || '—'} />
            </Text>
            <Text size="sm" lineClamp={4} style={{ whiteSpace: 'pre-line' }}>
              <WithPlaceholders text={body || '—'} />
            </Text>
          </div>
        </Group>
      </Paper>
    </Box>
  );
}

const pageSize = 50;

function Deliveries() {
  const { t } = useTranslation();
  const eventLabel = useEventLabel();
  const [status, setStatus] = useState<string | null>(null);
  const [channel, setChannel] = useState<string | null>(null);
  const [page, setPage] = useState(1);
  const url = `/admin/notifications/deliveries${query({ status, channel, page, pageSize })}`;
  const deliveries = useQuery({ queryKey: ['/admin/notifications/deliveries', url], queryFn: () => api.get<DeliveryPage>(url) });

  const statuses: DeliveryStatus[] = ['Pending', 'Sent', 'Failed', 'Skipped'];
  const channels: NotificationChannel[] = ['Push', 'WhatsApp', 'Sms'];
  const channelLabel = (c: NotificationChannel) =>
    t(`notifications.${c === 'Push' ? 'push' : c === 'WhatsApp' ? 'whatsApp' : 'sms'}`);
  const channelIcon = (c: NotificationChannel) =>
    c === 'Push' ? channelIcons.push : c === 'WhatsApp' ? channelIcons.whatsApp : channelIcons.sms;

  const active: ActiveFilter[] = [
    ...(status
      ? [
          {
            key: 'status',
            label: t(`notifications.status.${status}`),
            onRemove: () => {
              setStatus(null);
              setPage(1);
            },
          },
        ]
      : []),
    ...(channel
      ? [
          {
            key: 'channel',
            label: channelLabel(channel as NotificationChannel),
            onRemove: () => {
              setChannel(null);
              setPage(1);
            },
          },
        ]
      : []),
  ];

  const columns: Column<Delivery>[] = [
    {
      key: 'created',
      header: t('notifications.createdAt'),
      nowrap: true,
      render: (d) => (
        <Stack gap={0}>
          <Text size="sm">{formatDateTime(d.createdAt)}</Text>
          {d.sentAt && (
            <Text size="xs" c="dimmed">
              {t('notifications.sentAt')}: {formatDateTime(d.sentAt)}
            </Text>
          )}
        </Stack>
      ),
    },
    {
      key: 'event',
      header: t('notifications.title'),
      render: (d) => (
        <Stack gap={0}>
          <Text size="sm" fw={500}>
            {eventLabel(d.event)}
          </Text>
          <Text size="xs" c="dimmed">
            {t(`notifications.audience.${d.audience}`)}
          </Text>
        </Stack>
      ),
    },
    {
      key: 'channel',
      header: t('notifications.channel'),
      nowrap: true,
      render: (d) => {
        const Icon = channelIcon(d.channel);
        return (
          <Group gap={6} wrap="nowrap">
            <Icon size={16} aria-hidden />
            <Text size="sm">{channelLabel(d.channel)}</Text>
          </Group>
        );
      },
    },
    {
      key: 'recipient',
      header: t('notifications.recipient'),
      render: (d) => (
        <Stack gap={0}>
          <Text size="sm">
            <span dir="ltr">{d.recipient ?? '—'}</span>
          </Text>
          {d.userMobile && d.userMobile !== d.recipient && (
            <Text size="xs" c="dimmed">
              <span dir="ltr">{d.userMobile}</span>
            </Text>
          )}
        </Stack>
      ),
    },
    {
      key: 'status',
      header: t('common.status'),
      render: (d) => (
        <Stack gap={2} align="flex-start">
          <Badge color={statusColor[d.status]} variant="light">
            {t(`notifications.status.${d.status}`)}
          </Badge>
          {d.lastError && (
            <Text size="xs" c="red" lineClamp={2} maw={260}>
              {d.lastError}
            </Text>
          )}
        </Stack>
      ),
    },
    { key: 'attempts', header: t('notifications.attempts'), align: 'end', width: 100, render: (d) => d.attempts },
  ];

  return (
    <>
      <FilterBar
        active={active}
        onClearAll={() => {
          setStatus(null);
          setChannel(null);
          setPage(1);
        }}
        end={
          <Button
            variant="default"
            leftSection={<IconRefresh size={16} />}
            onClick={() => void deliveries.refetch()}
            loading={deliveries.isFetching}
          >
            {t('common.refresh')}
          </Button>
        }
      >
        <Select
          aria-label={t('common.status')}
          data={statuses.map((s) => ({ value: s, label: t(`notifications.status.${s}`) }))}
          value={status}
          onChange={(v) => {
            setStatus(v);
            setPage(1);
          }}
          clearable
          placeholder={`${t('common.status')}: ${t('common.all')}`}
          w={180}
        />
        <Select
          aria-label={t('notifications.channel')}
          data={channels.map((c) => ({ value: c, label: channelLabel(c) }))}
          value={channel}
          onChange={(v) => {
            setChannel(v);
            setPage(1);
          }}
          clearable
          placeholder={`${t('notifications.channel')}: ${t('common.all')}`}
          w={180}
        />
      </FilterBar>
      {deliveries.isError ? (
        <ErrorCard message={deliveries.error.message} onRetry={() => void deliveries.refetch()} />
      ) : (
        <DataTable
          columns={columns}
          rows={deliveries.data?.items}
          rowKey={(d) => d.id}
          rowStyle={(d) => (d.status === 'Failed' ? { backgroundColor: 'var(--mantine-color-red-light)' } : undefined)}
          loading={deliveries.isPending}
          minWidth={960}
          empty={<EmptyState icon={<IconSend size={28} />} title={t('notifications.noDeliveries')} />}
          paging={deliveries.data && { page, pageSize, total: deliveries.data.total, onChange: setPage }}
        />
      )}
    </>
  );
}

function Settings() {
  const settings = useQuery({ queryKey: [settingsUrl], queryFn: () => api.get<NotificationSettings>(settingsUrl) });
  if (settings.isError) return <ErrorCard message={settings.error.message} onRetry={() => void settings.refetch()} />;
  if (!settings.data) return <LoadingSkeleton kind="cards" />;
  return <SettingsForm settings={settings.data} />;
}

/** "1 day", "2 h", "45 min" for a minutes value. */
function useDuration() {
  const { t } = useTranslation();
  return (minutes: number) => {
    if (!minutes) return t('notifications.off');
    if (minutes % 1440 === 0) return t('notifications.days', { count: minutes / 1440 });
    if (minutes % 60 === 0) return t('notifications.hours', { count: minutes / 60 });
    return `${minutes} ${t('common.minutes')}`;
  };
}

function SettingsForm({ settings }: { settings: NotificationSettings }) {
  const { t } = useTranslation();
  const duration = useDuration();
  const queryClient = useQueryClient();
  const form = useForm({
    initialValues: { firstReminderMinutes: settings.firstReminderMinutes, secondReminderMinutes: settings.secondReminderMinutes },
  });
  const save = useMutation({
    mutationFn: (values: typeof form.values) => api.put(settingsUrl, values),
    onSuccess: async () => {
      await queryClient.invalidateQueries({ queryKey: [settingsUrl] });
      notifySaved();
    },
    onError: notifyError,
  });
  const providers = [
    { key: 'inApp', on: true },
    { key: 'push', on: settings.channels.push },
    { key: 'whatsApp', on: settings.channels.whatsApp },
    { key: 'sms', on: settings.channels.sms },
  ] as const;

  return (
    <SimpleGrid cols={{ base: 1, md: 2 }} spacing="md">
      <SectionCard
        title={t('notifications.settings')}
        description={t('notifications.reminderHint')}
        icon={<IconAlarm size={18} />}
      >
        <form onSubmit={form.onSubmit((values) => save.mutate(values))}>
          <Stack>
            <NumberInput
              label={t('notifications.firstReminder')}
              min={0}
              max={10080}
              step={60}
              allowDecimal={false}
              rightSection={
                <Text size="xs" c="dimmed">
                  {duration(form.values.firstReminderMinutes)}
                </Text>
              }
              rightSectionWidth={90}
              {...form.getInputProps('firstReminderMinutes')}
            />
            <NumberInput
              label={t('notifications.secondReminder')}
              min={0}
              max={10080}
              step={15}
              allowDecimal={false}
              rightSection={
                <Text size="xs" c="dimmed">
                  {duration(form.values.secondReminderMinutes)}
                </Text>
              }
              rightSectionWidth={90}
              {...form.getInputProps('secondReminderMinutes')}
            />
            <Group justify="flex-end">
              <Button type="submit" loading={save.isPending}>
                {t('common.save')}
              </Button>
            </Group>
          </Stack>
        </form>
      </SectionCard>
      <SectionCard
        title={t('notifications.channelStatus')}
        description={t('notifications.channelStatusHint')}
        icon={<IconPlugConnected size={18} />}
      >
        <SimpleGrid cols={2} spacing="sm">
          {providers.map((p) => {
            const Icon = channelIcons[p.key];
            return (
              <Paper key={p.key} withBorder radius="md" p="sm">
                <Group gap="sm" wrap="nowrap">
                  <ThemeIcon variant="light" color={p.on ? 'green' : 'gray'} radius="xl" size={36}>
                    <Icon size={18} />
                  </ThemeIcon>
                  <div>
                    <Text size="sm" fw={600}>
                      {t(`notifications.${p.key}`)}
                    </Text>
                    <Group gap={4} wrap="nowrap">
                      {p.on ? (
                        <IconCircleCheck size={14} color="var(--mantine-color-green-6)" />
                      ) : (
                        <IconCircleDashed size={14} color="var(--mantine-color-dimmed)" />
                      )}
                      <Text size="xs" c={p.on ? 'green' : 'dimmed'}>
                        {p.on ? t('notifications.connected') : t('notifications.notConfigured')}
                      </Text>
                    </Group>
                  </div>
                </Group>
              </Paper>
            );
          })}
        </SimpleGrid>
      </SectionCard>
    </SimpleGrid>
  );
}
