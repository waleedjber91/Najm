import { Button, Card, Group, SimpleGrid, Stack, Text, TextInput, Textarea } from '@mantine/core';
import { useForm } from '@mantine/form';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useTranslation } from 'react-i18next';
import { api } from '../api/client';
import type { ContactInfo, LocalizedText } from '../api/types';
import { PageHeader, QueryState } from '../components/common';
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
      <PageHeader title={t('navEngagement.contact')} />
      <QueryState query={contact}>{(data) => <ContactForm contact={data} />}</QueryState>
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
      notifySaved();
    },
    onError: notifyError,
  });

  return (
    <Card withBorder maw={900}>
      <form onSubmit={form.onSubmit((values) => save.mutate(values))}>
        <Stack>
          <Text size="sm" c="dimmed">
            {t('contact.hint')}
          </Text>
          <SimpleGrid cols={{ base: 1, sm: 2 }}>
            <TextInput label={t('contact.whatsApp')} description={t('contact.phoneHint')} dir="ltr" {...form.getInputProps('whatsApp')} />
            <TextInput label={t('contact.phone')} description={t('contact.phoneHint')} dir="ltr" {...form.getInputProps('phone')} />
            <TextInput label={t('contact.email')} type="email" dir="ltr" {...form.getInputProps('email')} />
            <TextInput label={t('contact.website')} placeholder="https://" dir="ltr" {...form.getInputProps('website')} />
            <TextInput label={t('contact.addressAr')} dir="rtl" {...form.getInputProps('addressAr')} />
            <TextInput label={t('contact.addressEn')} dir="ltr" {...form.getInputProps('addressEn')} />
            <TextInput label={t('contact.hoursAr')} dir="rtl" {...form.getInputProps('hoursAr')} />
            <TextInput label={t('contact.hoursEn')} dir="ltr" {...form.getInputProps('hoursEn')} />
            <Textarea label={t('contact.messageAr')} dir="rtl" autosize minRows={2} {...form.getInputProps('messageAr')} />
            <Textarea label={t('contact.messageEn')} dir="ltr" autosize minRows={2} {...form.getInputProps('messageEn')} />
          </SimpleGrid>
          <Group justify="flex-end">
            <Button type="submit" loading={save.isPending}>
              {t('common.save')}
            </Button>
          </Group>
        </Stack>
      </form>
    </Card>
  );
}
