import {
  ActionIcon,
  Button,
  Center,
  FileButton,
  Group,
  Image,
  Input,
  Modal,
  NumberInput,
  Paper,
  Stack,
  Switch,
  Table,
  Text,
  TextInput,
} from '@mantine/core';
import { useForm } from '@mantine/form';
import { IconCar, IconPencil, IconPlus, IconTrash, IconUpload } from '@tabler/icons-react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useEffect, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { api, apiUrl } from '../api/client';
import type { Lookup, LookupBody } from '../api/types';
import { PageHeader, QueryState, StatusBadge } from '../components/common';
import { notifyError, notifySaved } from '../lib/feedback';

const maxLogoBytes = 512 * 1024;

/** A make's logo, or a car icon when it has none. */
export function LogoThumb({ url, size = 36 }: { url?: string | null; size?: number }) {
  return (
    <Paper withBorder radius="md" w={size} h={size} style={{ overflow: 'hidden', flexShrink: 0 }}>
      {url ? (
        <Image src={apiUrl(url)} w={size} h={size} fit="contain" p={4} alt="" />
      ) : (
        <Center w={size} h={size}>
          <IconCar size={size * 0.5} color="var(--mantine-color-dimmed)" />
        </Center>
      )}
    </Paper>
  );
}

/**
 * Generic list for simple bilingual lookups: service categories, vehicle categories, makes, colors.
 * With `logos` (vehicle makes) each item can also have a logo picture, shown next to the car in the apps.
 */
export function LookupPage({ endpoint, titleKey, logos = false }: { endpoint: string; titleKey: string; logos?: boolean }) {
  const { t } = useTranslation();
  const items = useQuery({ queryKey: [endpoint], queryFn: () => api.get<Lookup[]>(endpoint) });
  const [editing, setEditing] = useState<Lookup | 'new' | null>(null);

  return (
    <>
      <PageHeader title={t(titleKey)}>
        <Button leftSection={<IconPlus size={16} />} onClick={() => setEditing('new')}>
          {t('common.add')}
        </Button>
      </PageHeader>
      <QueryState query={items} isEmpty={(d) => d.length === 0}>
        {(data) => (
          <Table striped highlightOnHover withTableBorder>
            <Table.Thead>
              <Table.Tr>
                {logos && <Table.Th w={64}>{t('lookups.logo')}</Table.Th>}
                <Table.Th>{t('common.nameAr')}</Table.Th>
                <Table.Th>{t('common.nameEn')}</Table.Th>
                <Table.Th>{t('common.sortOrder')}</Table.Th>
                <Table.Th>{t('common.status')}</Table.Th>
                <Table.Th />
              </Table.Tr>
            </Table.Thead>
            <Table.Tbody>
              {data.map((item) => (
                <Table.Tr key={item.id}>
                  {logos && (
                    <Table.Td>
                      <LogoThumb url={item.logoUrl} />
                    </Table.Td>
                  )}
                  <Table.Td>{item.nameAr}</Table.Td>
                  <Table.Td>{item.nameEn}</Table.Td>
                  <Table.Td>{item.sortOrder}</Table.Td>
                  <Table.Td>
                    <StatusBadge active={item.isActive} />
                  </Table.Td>
                  <Table.Td>
                    <ActionIcon variant="subtle" aria-label={t('common.edit')} onClick={() => setEditing(item)}>
                      <IconPencil size={16} />
                    </ActionIcon>
                  </Table.Td>
                </Table.Tr>
              ))}
            </Table.Tbody>
          </Table>
        )}
      </QueryState>
      {editing && (
        <LookupForm endpoint={endpoint} item={editing === 'new' ? null : editing} logos={logos} onClose={() => setEditing(null)} />
      )}
    </>
  );
}

export function LookupForm({
  endpoint,
  item,
  onClose,
  extra,
  invalidate,
  logos = false,
}: {
  endpoint: string;
  item: Lookup | null;
  onClose: () => void;
  /** Show the logo picker (vehicle makes). */
  logos?: boolean;
  /** Extra body fields (e.g. makeId for models). */
  extra?: Record<string, unknown>;
  invalidate?: unknown[];
}) {
  const { t } = useTranslation();
  const queryClient = useQueryClient();
  const form = useForm<LookupBody>({
    initialValues: {
      nameEn: item?.nameEn ?? '',
      nameAr: item?.nameAr ?? '',
      sortOrder: item?.sortOrder ?? 0,
      isActive: item?.isActive ?? true,
    },
    validate: {
      nameEn: (v) => (v.trim() ? null : t('common.nameEn')),
      nameAr: (v) => (v.trim() ? null : t('common.nameAr')),
    },
  });

  // The picked file (uploaded on save) or `null` to remove the current logo; undefined = unchanged.
  const [logo, setLogo] = useState<File | null | undefined>(undefined);
  const [preview, setPreview] = useState<string | null>(null);
  // Frees the previous preview picture when it is replaced or the form closes.
  useEffect(() => (preview ? () => URL.revokeObjectURL(preview) : undefined), [preview]);
  const [logoError, setLogoError] = useState<string | null>(null);
  const shownLogo = logo === null ? null : (preview ?? (item?.logoUrl ? apiUrl(item.logoUrl) : null));

  const pickLogo = (file: File | null) => {
    if (!file) return;
    if (file.size > maxLogoBytes) {
      setLogoError(t('lookups.logoTooLarge'));
      return;
    }
    setLogoError(null);
    setLogo(file);
    setPreview(URL.createObjectURL(file));
  };

  const save = useMutation({
    mutationFn: async (values: LookupBody) => {
      const saved = item
        ? await api.put<Lookup>(`${endpoint}/${item.id}`, { ...values, ...extra })
        : await api.post<Lookup>(endpoint, { ...values, ...extra });
      if (logos && logo) {
        await api.upload(`${endpoint}/${saved.id}/logo`, logo);
      } else if (logos && logo === null && item?.logoUrl) {
        await api.delete(`${endpoint}/${saved.id}/logo`);
      }
    },
    onSuccess: async () => {
      await queryClient.invalidateQueries({ queryKey: invalidate ?? [endpoint] });
      notifySaved();
      onClose();
    },
    onError: notifyError,
  });

  return (
    <Modal opened onClose={onClose} title={item ? t('lookups.editTitle') : t('lookups.newTitle')}>
      <form onSubmit={form.onSubmit((values) => save.mutate(values))}>
        <Stack>
          <TextInput label={t('common.nameAr')} dir="rtl" required {...form.getInputProps('nameAr')} data-autofocus />
          <TextInput label={t('common.nameEn')} dir="ltr" required {...form.getInputProps('nameEn')} />
          <NumberInput label={t('common.sortOrder')} allowDecimal={false} {...form.getInputProps('sortOrder')} />
          <Switch label={t('common.active')} {...form.getInputProps('isActive', { type: 'checkbox' })} />
          {logos && (
            <Input.Wrapper label={t('lookups.logo')} description={t('lookups.logoHint')} error={logoError}>
              <Group mt="xs" align="center">
                <Paper withBorder radius="md" w={72} h={72} style={{ overflow: 'hidden' }}>
                  {shownLogo ? (
                    <Image src={shownLogo} w={72} h={72} fit="contain" p={6} alt={t('lookups.logo')} />
                  ) : (
                    <Center w={72} h={72}>
                      <Text size="xs" c="dimmed" ta="center">
                        {t('lookups.noLogo')}
                      </Text>
                    </Center>
                  )}
                </Paper>
                <Stack gap={6}>
                  <FileButton onChange={pickLogo} accept="image/png,image/jpeg,image/webp">
                    {(props) => (
                      <Button {...props} variant="light" size="xs" leftSection={<IconUpload size={14} />}>
                        {shownLogo ? t('lookups.replaceLogo') : t('lookups.chooseLogo')}
                      </Button>
                    )}
                  </FileButton>
                  {shownLogo && (
                    <Button
                      variant="subtle"
                      color="red"
                      size="xs"
                      leftSection={<IconTrash size={14} />}
                      onClick={() => {
                        setLogoError(null);
                        setPreview(null);
                        setLogo(item?.logoUrl ? null : undefined);
                      }}
                    >
                      {t('lookups.removeLogo')}
                    </Button>
                  )}
                </Stack>
              </Group>
            </Input.Wrapper>
          )}
          <Group justify="flex-end">
            <Button variant="default" onClick={onClose}>
              {t('common.cancel')}
            </Button>
            <Button type="submit" loading={save.isPending}>
              {t('common.save')}
            </Button>
          </Group>
        </Stack>
      </form>
    </Modal>
  );
}
