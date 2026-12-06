import { Box, Button, Grid, Group, Paper, SimpleGrid, Stack, Text, TextInput, Textarea, ThemeIcon } from '@mantine/core';
import {
  IconAddressBook,
  IconBrandWhatsapp,
  IconClock,
  IconDeviceFloppy,
  IconEye,
  IconMail,
  IconMapPin,
  IconMessage,
  IconPhone,
  IconWorld,
} from '@tabler/icons-react';
import { useForm } from '@mantine/form';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useTranslation } from 'react-i18next';
import { api } from '../api/client';
import type { ContactInfo, LocalizedText } from '../api/types';
import { ErrorCard, LoadingSkeleton, PageHeader, SectionCard } from '../components/ui';
import { notifyError, notifySaved } from '../lib/feedback';

const url = '/admin/contact';

interface Values {
  whatsApp: string;
  phone: string;
  email: string;
  website: string;
  addressEn: string;
  addressAr: string;
  hoursEn: string;
  hoursAr: string;
  messageEn: string;
  messageAr: string;
}

/** Both languages, or null when both are empty (one filled is used for both). */
function text(en: string, ar: string): LocalizedText | null {
  const e = en.trim();
  const a = ar.trim();
  return e || a ? { en: e || a, ar: a || e } : null;
}

export function ContactPage() {
  const { t } = useTranslation();
  const contact = useQuery({ queryKey: [url], queryFn: () => api.get<ContactInfo>(url) });
  return (
    <>
      <PageHeader title={t('navEngagement.contact')} subtitle={t('contact.hint')} />
      {contact.isError ? (
        <ErrorCard message={contact.error.message} onRetry={() => void contact.refetch()} />
      ) : !contact.data ? (
        <LoadingSkeleton kind="cards" />
      ) : (
        <ContactForm contact={contact.data} />
      )}
    </>
  );
}

function ContactForm({ contact }: { contact: ContactInfo }) {
  const { t } = useTranslation();
  const queryClient = useQueryClient();
  const form = useForm<Values>({
    initialValues: {
      whatsApp: contact.whatsApp ?? '',
      phone: contact.phone ?? '',
      email: contact.email ?? '',
      website: contact.website ?? '',
      addressEn: contact.address?.en ?? '',
      addressAr: contact.address?.ar ?? '',
      hoursEn: contact.workingHours?.en ?? '',
      hoursAr: contact.workingHours?.ar ?? '',
      messageEn: contact.message?.en ?? '',
      messageAr: contact.message?.ar ?? '',
    },
  });

  const save = useMutation({
    mutationFn: (v: Values) =>
      api.put<ContactInfo>(url, {
        whatsApp: v.whatsApp.trim() || null,
        phone: v.phone.trim() || null,
        email: v.email.trim() || null,
        website: v.website.trim() || null,
        address: text(v.addressEn, v.addressAr),
        workingHours: text(v.hoursEn, v.hoursAr),
        message: text(v.messageEn, v.messageAr),
      }),
    onSuccess: async (saved) => {
      queryClient.setQueryData([url], saved);
      form.resetDirty();
      notifySaved();
    },
    onError: notifyError,
  });

  return (
    <form onSubmit={form.onSubmit((values) => save.mutate(values))}>
      <Grid gap="md">
        <Grid.Col span={{ base: 12, lg: 7 }}>
          <Stack gap="md">
            <SectionCard title={t('contact.channels')} icon={<IconAddressBook size={18} />}>
              <SimpleGrid cols={{ base: 1, sm: 2 }}>
                <TextInput
                  label={t('contact.whatsApp')}
                  description={t('contact.phoneHint')}
                  dir="ltr"
                  leftSection={<IconBrandWhatsapp size={16} />}
                  {...form.getInputProps('whatsApp')}
                />
                <TextInput
                  label={t('contact.phone')}
                  description={t('contact.phoneHint')}
                  dir="ltr"
                  leftSection={<IconPhone size={16} />}
                  {...form.getInputProps('phone')}
                />
                <TextInput
                  label={t('contact.email')}
                  type="email"
                  dir="ltr"
                  leftSection={<IconMail size={16} />}
                  {...form.getInputProps('email')}
                />
                <TextInput
                  label={t('contact.website')}
                  placeholder="https://"
                  dir="ltr"
                  leftSection={<IconWorld size={16} />}
                  {...form.getInputProps('website')}
                />
              </SimpleGrid>
            </SectionCard>
            <SectionCard title={t('contact.place')} icon={<IconMapPin size={18} />}>
              <SimpleGrid cols={{ base: 1, sm: 2 }}>
                <TextInput label={t('contact.addressAr')} dir="rtl" {...form.getInputProps('addressAr')} />
                <TextInput label={t('contact.addressEn')} dir="ltr" {...form.getInputProps('addressEn')} />
                <TextInput label={t('contact.hoursAr')} dir="rtl" {...form.getInputProps('hoursAr')} />
                <TextInput label={t('contact.hoursEn')} dir="ltr" {...form.getInputProps('hoursEn')} />
              </SimpleGrid>
            </SectionCard>
            <SectionCard title={t('contact.messageTitle')} icon={<IconMessage size={18} />}>
              <SimpleGrid cols={{ base: 1, sm: 2 }}>
                <Textarea label={t('contact.messageAr')} dir="rtl" autosize minRows={3} {...form.getInputProps('messageAr')} />
                <Textarea label={t('contact.messageEn')} dir="ltr" autosize minRows={3} {...form.getInputProps('messageEn')} />
              </SimpleGrid>
            </SectionCard>
            <Group justify="flex-end" gap="sm">
              <Text size="sm" c={form.isDirty() ? 'orange' : 'dimmed'}>
                {form.isDirty() ? t('common.unsavedChanges') : t('common.allSaved')}
              </Text>
              <Button type="submit" loading={save.isPending} leftSection={<IconDeviceFloppy size={16} />}>
                {t('common.save')}
              </Button>
            </Group>
          </Stack>
        </Grid.Col>
        <Grid.Col span={{ base: 12, lg: 5 }}>
          <Box pos="sticky" top="calc(var(--app-shell-header-height, 60px) + var(--mantine-spacing-md))">
            <ContactPreview values={form.values} />
          </Box>
        </Grid.Col>
      </Grid>
    </form>
  );
}

/** The contact cards as the customer app lists them, in the admin's current language. */
function ContactPreview({ values }: { values: Values }) {
  const { t, i18n } = useTranslation();
  const ar = i18n.language.startsWith('ar');
  const pick = (en: string, arText: string) => (ar ? arText.trim() || en.trim() : en.trim() || arText.trim());
  const items = [
    {
      key: 'wa',
      icon: <IconBrandWhatsapp size={18} />,
      color: 'green',
      label: t('contact.whatsApp'),
      value: values.whatsApp.trim(),
      ltr: true,
    },
    {
      key: 'phone',
      icon: <IconPhone size={18} />,
      color: 'blue',
      label: t('contact.phone'),
      value: values.phone.trim(),
      ltr: true,
    },
    {
      key: 'mail',
      icon: <IconMail size={18} />,
      color: 'grape',
      label: t('contact.email'),
      value: values.email.trim(),
      ltr: true,
    },
    {
      key: 'web',
      icon: <IconWorld size={18} />,
      color: 'cyan',
      label: t('contact.website'),
      value: values.website.trim(),
      ltr: true,
    },
    {
      key: 'addr',
      icon: <IconMapPin size={18} />,
      color: 'orange',
      label: t('contact.address'),
      value: pick(values.addressEn, values.addressAr),
    },
    {
      key: 'hours',
      icon: <IconClock size={18} />,
      color: 'indigo',
      label: t('contact.hours'),
      value: pick(values.hoursEn, values.hoursAr),
    },
  ].filter((i) => i.value);
  const message = pick(values.messageEn, values.messageAr);

  return (
    <SectionCard title={t('contact.preview')} description={t('contact.previewHint')} icon={<IconEye size={18} />}>
      <Stack gap="sm" p="sm" bg="var(--app-surface-muted)" style={{ borderRadius: 'var(--mantine-radius-md)' }}>
        {message && (
          <Text size="sm" style={{ whiteSpace: 'pre-line' }}>
            {message}
          </Text>
        )}
        {items.length === 0 && !message ? (
          <Text size="sm" c="dimmed" ta="center" py="lg">
            {t('contact.previewEmpty')}
          </Text>
        ) : (
          items.map((i) => (
            <Paper key={i.key} withBorder radius="md" p="sm">
              <Group gap="sm" wrap="nowrap">
                <ThemeIcon variant="light" color={i.color} radius="xl" size={36}>
                  {i.icon}
                </ThemeIcon>
                <div style={{ minWidth: 0 }}>
                  <Text size="xs" c="dimmed">
                    {i.label}
                  </Text>
                  <Text size="sm" fw={500} truncate>
                    {i.ltr ? <span dir="ltr">{i.value}</span> : i.value}
                  </Text>
                </div>
              </Group>
            </Paper>
          ))
        )}
      </Stack>
    </SectionCard>
  );
}
