import {
  Alert,
  Badge,
  Button,
  Card,
  Checkbox,
  Code,
  Group,
  Modal,
  NumberInput,
  Pagination,
  Select,
  SimpleGrid,
  Stack,
  Table,
  Tabs,
  Text,
  TextInput,
  Textarea,
} from '@mantine/core';
import { useForm } from '@mantine/form';
import { IconPencil } from '@tabler/icons-react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { api, query } from '../api/client';
import type {
  DeliveryPage,
  DeliveryStatus,
  NotificationChannel,
  NotificationSettings,
  NotificationTemplate,
  NotificationTemplateBody,
} from '../api/types';
import { PageHeader, QueryState } from '../components/common';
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
      <PageHeader title={t('navEngagement.notifications')} />
      <Tabs defaultValue="templates" keepMounted={false}>
        <Tabs.List mb="md">
          <Tabs.Tab value="templates">{t('notifications.templates')}</Tabs.Tab>
          <Tabs.Tab value="deliveries">{t('notifications.deliveries')}</Tabs.Tab>
          <Tabs.Tab value="settings">{t('notifications.settings')}</Tabs.Tab>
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

function ChannelBadges({ template }: { template: NotificationTemplate }) {
  const { t } = useTranslation();
  const on = [
    template.inApp && t('notifications.inApp'),
    template.push && t('notifications.push'),
    template.whatsApp && t('notifications.whatsApp'),
    template.sms && t('notifications.sms'),
  ].filter(Boolean) as string[];
  return (
    <Group gap={4}>
      {on.map((label) => (
        <Badge key={label} variant="light" size="sm">
          {label}
        </Badge>
      ))}
    </Group>
  );
}

function Templates() {
  const { t, i18n } = useTranslation();
  const eventLabel = useEventLabel();
  const templates = useQuery({ queryKey: [templatesUrl], queryFn: () => api.get<NotificationTemplate[]>(templatesUrl) });
  const settings = useQuery({ queryKey: [settingsUrl], queryFn: () => api.get<NotificationSettings>(settingsUrl) });
  const [editing, setEditing] = useState<NotificationTemplate | null>(null);
  const lang = i18n.language === 'ar' ? 'ar' : 'en';

  return (
    <>
      <Text c="dimmed" size="sm" mb="md">
        {t('notifications.templatesHint')}
      </Text>
      <QueryState query={templates}>
        {(data) => (
          <Table.ScrollContainer minWidth={800}>
            <Table verticalSpacing="sm" highlightOnHover>
              <Table.Thead>
                <Table.Tr>
                  <Table.Th>{t('notifications.title')}</Table.Th>
                  <Table.Th>{t('notifications.body')}</Table.Th>
                  <Table.Th>{t('notifications.channels')}</Table.Th>
                  <Table.Th />
                </Table.Tr>
              </Table.Thead>
              <Table.Tbody>
                {data.map((template) => (
                  <Table.Tr key={template.event}>
                    <Table.Td>
                      <Text fw={600} size="sm">
                        {eventLabel(template.event)}
                      </Text>
                      <Group gap={4}>
                        <Badge size="xs" variant="outline" color={template.audience === 'Employee' ? 'grape' : 'blue'}>
                          {t(`notifications.audience.${template.audience}`)}
                        </Badge>
                        {template.isCustomized && (
                          <Badge size="xs" color="orange" variant="light">
                            {t('notifications.customized')}
                          </Badge>
                        )}
                      </Group>
                    </Table.Td>
                    <Table.Td maw={420}>
                      <Text size="sm" fw={500}>
                        {template.title[lang]}
                      </Text>
                      <Text size="sm" c="dimmed" lineClamp={2}>
                        {template.body[lang]}
                      </Text>
                    </Table.Td>
                    <Table.Td>
                      <ChannelBadges template={template} />
                    </Table.Td>
                    <Table.Td>
                      <Button size="xs" variant="subtle" leftSection={<IconPencil size={14} />} onClick={() => setEditing(template)}>
                        {t('common.edit')}
                      </Button>
                    </Table.Td>
                  </Table.Tr>
                ))}
              </Table.Tbody>
            </Table>
          </Table.ScrollContainer>
        )}
      </QueryState>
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

  const channel = (key: 'push' | 'whatsApp' | 'sms') => (
    <Checkbox
      label={channels && !channels[key] ? `${t(`notifications.${key}`)} (${t('notifications.notConfigured')})` : t(`notifications.${key}`)}
      {...form.getInputProps(key, { type: 'checkbox' })}
    />
  );

  return (
    <Modal opened onClose={onClose} title={eventLabel(template.event)} size="xl">
      <form onSubmit={form.onSubmit((values) => save.mutate(values))}>
        <Stack>
          <Group gap={6}>
            <Text size="sm" c="dimmed">
              {t('notifications.placeholders')}:
            </Text>
            {template.placeholders.map((p) => (
              <Code key={p}>{`{${p}}`}</Code>
            ))}
          </Group>
          <SimpleGrid cols={{ base: 1, sm: 2 }}>
            <TextInput label={t('notifications.titleAr')} dir="rtl" required maxLength={100} {...form.getInputProps('title.ar')} />
            <TextInput label={t('notifications.titleEn')} dir="ltr" required maxLength={100} {...form.getInputProps('title.en')} />
            <Textarea label={t('notifications.bodyAr')} dir="rtl" required autosize minRows={3} maxLength={500} {...form.getInputProps('body.ar')} />
            <Textarea label={t('notifications.bodyEn')} dir="ltr" required autosize minRows={3} maxLength={500} {...form.getInputProps('body.en')} />
          </SimpleGrid>
          <Stack gap="xs">
            <Text size="sm" fw={500}>
              {t('notifications.channels')}
            </Text>
            <Group>
              <Checkbox label={t('notifications.inApp')} {...form.getInputProps('inApp', { type: 'checkbox' })} />
              {channel('push')}
              {channel('whatsApp')}
              {channel('sms')}
            </Group>
          </Stack>
          <Group justify="space-between">
            <Button
              variant="subtle"
              color="orange"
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

  return (
    <>
      <Group align="flex-end" mb="md">
        <Select
          label={t('common.status')}
          data={statuses.map((s) => ({ value: s, label: t(`notifications.status.${s}`) }))}
          value={status}
          onChange={(v) => {
            setStatus(v);
            setPage(1);
          }}
          clearable
          placeholder={t('common.all')}
          w={180}
        />
        <Select
          label={t('notifications.channels')}
          data={channels.map((c) => ({ value: c, label: channelLabel(c) }))}
          value={channel}
          onChange={(v) => {
            setChannel(v);
            setPage(1);
          }}
          clearable
          placeholder={t('common.all')}
          w={180}
        />
        <Button variant="default" onClick={() => void deliveries.refetch()}>
          {t('common.retry')}
        </Button>
      </Group>
      <QueryState query={deliveries} isEmpty={(d) => d.items.length === 0}>
        {(data) => (
          <>
            <Table.ScrollContainer minWidth={900}>
              <Table verticalSpacing="xs" highlightOnHover>
                <Table.Thead>
                  <Table.Tr>
                    <Table.Th>{t('notifications.createdAt')}</Table.Th>
                    <Table.Th>{t('notifications.title')}</Table.Th>
                    <Table.Th>{t('notifications.channels')}</Table.Th>
                    <Table.Th>{t('notifications.recipient')}</Table.Th>
                    <Table.Th>{t('common.status')}</Table.Th>
                    <Table.Th>{t('notifications.attempts')}</Table.Th>
                  </Table.Tr>
                </Table.Thead>
                <Table.Tbody>
                  {data.items.map((d) => (
                    <Table.Tr key={d.id}>
                      <Table.Td>
                        <Text size="sm">{formatDateTime(d.createdAt)}</Text>
                        {d.sentAt && (
                          <Text size="xs" c="dimmed">
                            {t('notifications.sentAt')}: {formatDateTime(d.sentAt)}
                          </Text>
                        )}
                      </Table.Td>
                      <Table.Td>
                        <Text size="sm">{eventLabel(d.event)}</Text>
                        <Text size="xs" c="dimmed">
                          {t(`notifications.audience.${d.audience}`)}
                        </Text>
                      </Table.Td>
                      <Table.Td>{channelLabel(d.channel)}</Table.Td>
                      <Table.Td dir="ltr">
                        <Text size="sm">{d.recipient ?? '—'}</Text>
                        <Text size="xs" c="dimmed">
                          {d.userMobile}
                        </Text>
                      </Table.Td>
                      <Table.Td>
                        <Badge color={statusColor[d.status]} variant="light">
                          {t(`notifications.status.${d.status}`)}
                        </Badge>
                        {d.lastError && (
                          <Text size="xs" c="dimmed">
                            {d.lastError}
                          </Text>
                        )}
                      </Table.Td>
                      <Table.Td>{d.attempts}</Table.Td>
                    </Table.Tr>
                  ))}
                </Table.Tbody>
              </Table>
            </Table.ScrollContainer>
            {data.total > pageSize && (
              <Group justify="flex-end" mt="md">
                <Pagination value={page} total={Math.ceil(data.total / pageSize)} onChange={setPage} />
              </Group>
            )}
          </>
        )}
      </QueryState>
    </>
  );
}

function Settings() {
  const settings = useQuery({ queryKey: [settingsUrl], queryFn: () => api.get<NotificationSettings>(settingsUrl) });
  return <QueryState query={settings}>{(data) => <SettingsForm settings={data} />}</QueryState>;
}

function SettingsForm({ settings }: { settings: NotificationSettings }) {
  const { t } = useTranslation();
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
  const status = (on: boolean, label: string) => (
    <Badge color={on ? 'green' : 'gray'} variant="light">
      {label}: {on ? t('common.active') : t('notifications.notConfigured')}
    </Badge>
  );

  return (
    <SimpleGrid cols={{ base: 1, md: 2 }}>
      <Card withBorder>
        <form onSubmit={form.onSubmit((values) => save.mutate(values))}>
          <Stack>
            <NumberInput label={t('notifications.firstReminder')} min={0} max={10080} allowDecimal={false} {...form.getInputProps('firstReminderMinutes')} />
            <NumberInput label={t('notifications.secondReminder')} min={0} max={10080} allowDecimal={false} {...form.getInputProps('secondReminderMinutes')} />
            <Text size="sm" c="dimmed">
              {t('notifications.reminderHint')}
            </Text>
            <Group justify="flex-end">
              <Button type="submit" loading={save.isPending}>
                {t('common.save')}
              </Button>
            </Group>
          </Stack>
        </form>
      </Card>
      <Card withBorder>
        <Text fw={600} mb="xs">
          {t('notifications.channelStatus')}
        </Text>
        <Group gap="xs" mb="sm">
          {status(true, t('notifications.inApp'))}
          {status(settings.channels.push, t('notifications.push'))}
          {status(settings.channels.whatsApp, t('notifications.whatsApp'))}
          {status(settings.channels.sms, t('notifications.sms'))}
        </Group>
        <Alert variant="light" color="gray">
          {t('notifications.channelStatusHint')}
        </Alert>
      </Card>
    </SimpleGrid>
  );
}
