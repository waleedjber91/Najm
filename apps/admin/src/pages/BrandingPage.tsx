import { Button, Card, ColorInput, Group, Paper, SegmentedControl, SimpleGrid, Stack, Text, TextInput, Title } from '@mantine/core';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { api } from '../api/client';
import type { Branding } from '../api/types';
import { PageHeader, QueryState } from '../components/common';
import { brandingKey, defaultLogo } from '../lib/branding';
import { notifyError, notifySaved } from '../lib/feedback';
import { formatDateTime } from '../lib/format';

/** Name, colour, logo and default language for the admin site and both apps. */
export function BrandingPage() {
  const { t } = useTranslation();
  const settings = useQuery({ queryKey: ['/admin/branding'], queryFn: () => api.get<Branding>('/admin/branding') });
  return (
    <>
      <PageHeader title={t('branding.title')} />
      <Text c="dimmed" size="sm" mb="md">
        {t('branding.hint')}
      </Text>
      <QueryState query={settings}>{(data) => <BrandingForm key={data.updatedAt ?? 'default'} initial={data} />}</QueryState>
    </>
  );
}

function BrandingForm({ initial }: { initial: Branding }) {
  const { t } = useTranslation();
  const queryClient = useQueryClient();
  const [value, setValue] = useState(initial);

  const save = useMutation({
    mutationFn: () =>
      api.put<Branding>('/admin/branding', {
        appName: value.appName,
        primaryColor: value.primaryColor,
        logoUrl: value.logoUrl || null,
        defaultLanguage: value.defaultLanguage,
      }),
    onSuccess: (saved) => {
      queryClient.setQueryData(['/admin/branding'], saved);
      queryClient.setQueryData(brandingKey, saved);
      notifySaved();
    },
    onError: notifyError,
  });

  return (
    <SimpleGrid cols={{ base: 1, md: 2 }}>
      <Card withBorder>
        <form
          onSubmit={(e) => {
            e.preventDefault();
            save.mutate();
          }}
        >
          <Stack>
            <TextInput
              label={t('branding.appNameEn')}
              value={value.appName.en}
              onChange={(e) => setValue({ ...value, appName: { ...value.appName, en: e.currentTarget.value } })}
              maxLength={40}
              required
              dir="ltr"
            />
            <TextInput
              label={t('branding.appNameAr')}
              value={value.appName.ar}
              onChange={(e) => setValue({ ...value, appName: { ...value.appName, ar: e.currentTarget.value } })}
              maxLength={40}
              required
              dir="rtl"
            />
            <ColorInput
              label={t('branding.primaryColor')}
              value={value.primaryColor}
              onChange={(primaryColor) => setValue({ ...value, primaryColor })}
              format="hex"
              swatches={['#0B5FFF', '#0E7C66', '#1F2937', '#7C3AED', '#D97706', '#DC2626']}
              dir="ltr"
            />
            <TextInput
              label={t('branding.logoUrl')}
              description={t('branding.logoHint')}
              placeholder="https://…"
              value={value.logoUrl ?? ''}
              onChange={(e) => setValue({ ...value, logoUrl: e.currentTarget.value })}
              type="url"
              dir="ltr"
            />
            <div>
              <Text size="sm" fw={500} mb={4}>
                {t('branding.defaultLanguage')}
              </Text>
              <SegmentedControl
                aria-label={t('branding.defaultLanguage')}
                value={value.defaultLanguage}
                onChange={(v) => setValue({ ...value, defaultLanguage: v as 'ar' | 'en' })}
                data={[
                  { value: 'ar', label: t('branding.arabic') },
                  { value: 'en', label: t('branding.english') },
                ]}
              />
            </div>
            <Group justify="space-between">
              <Text size="xs" c="dimmed">
                {initial.updatedAt && t('branding.lastSaved', { date: formatDateTime(initial.updatedAt) })}
              </Text>
              <Button type="submit" loading={save.isPending}>
                {t('common.save')}
              </Button>
            </Group>
          </Stack>
        </form>
      </Card>

      <Card withBorder>
        <Title order={5} mb="sm">
          {t('branding.preview')}
        </Title>
        <Paper p="md" radius="md" style={{ background: value.primaryColor, color: 'white' }}>
          <Group gap="sm">
            <img
              src={value.logoUrl?.startsWith('https://') ? value.logoUrl : defaultLogo}
              alt=""
              width={48}
              height={48}
              style={{ objectFit: 'contain' }}
            />
            <div>
              <Text fw={700} fz="lg">
                {value.appName.ar}
              </Text>
              <Text size="sm" dir="ltr">
                {value.appName.en}
              </Text>
            </div>
          </Group>
        </Paper>
        <Group mt="md">
          <Button color={value.primaryColor}>{value.appName.en}</Button>
          <Button variant="light" color={value.primaryColor}>
            {value.appName.ar}
          </Button>
        </Group>
      </Card>
    </SimpleGrid>
  );
}
