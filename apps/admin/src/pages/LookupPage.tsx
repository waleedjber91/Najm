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
  Text,
  TextInput,
  Tooltip,
  VisuallyHidden,
  ColorSwatch,
} from '@mantine/core';
import { useForm } from '@mantine/form';
import { IconCar, IconPencil, IconPlus, IconTrash, IconUpload } from '@tabler/icons-react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useEffect, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { api, apiUrl } from '../api/client';
import type { Lookup, LookupBody } from '../api/types';
import { DataTable, EmptyState, ErrorCard, FilterBar, PageHeader, StatusBadge, type Column } from '../components/ui';
import { colorSwatch } from '../lib/colors';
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
 * With `swatches` (colors) each name gets a colour sample.
 */
export function LookupPage({
  endpoint,
  titleKey,
  logos = false,
  swatches = false,
}: {
  endpoint: string;
  titleKey: string;
  logos?: boolean;
  swatches?: boolean;
}) {
  const { t } = useTranslation();
  const items = useQuery({ queryKey: [endpoint], queryFn: () => api.get<Lookup[]>(endpoint) });
  const [editing, setEditing] = useState<Lookup | 'new' | null>(null);
  const [search, setSearch] = useState('');
  const term = search.trim().toLowerCase();
  const rows = items.data?.filter((i) => !term || i.nameEn.toLowerCase().includes(term) || i.nameAr.includes(term));

  const columns: Column<Lookup>[] = [
    ...(logos
      ? [
          {
            key: 'logo',
            header: t('lookups.logo'),
            width: 72,
            render: (item: Lookup) => <LogoThumb url={item.logoUrl} size={40} />,
          },
        ]
      : []),
    {
      key: 'nameAr',
      header: t('common.nameAr'),
      render: (item) => (
        <Group gap="sm" wrap="nowrap">
          {swatches && <Swatch nameEn={item.nameEn} />}
          <Text size="sm" fw={500} dir="rtl">
            {item.nameAr}
          </Text>
        </Group>
      ),
    },
    {
      key: 'nameEn',
      header: t('common.nameEn'),
      render: (item) => (
        <Text size="sm" dir="ltr">
          {item.nameEn}
        </Text>
      ),
    },
    { key: 'sort', header: t('common.sortOrder'), align: 'end', width: 110, render: (item) => item.sortOrder },
    { key: 'status', header: t('common.status'), width: 130, render: (item) => <StatusBadge active={item.isActive} /> },
    {
      key: 'edit',
      header: <VisuallyHidden>{t('common.actions')}</VisuallyHidden>,
      align: 'end',
      width: 64,
      render: (item) => (
        <Tooltip label={t('common.edit')}>
          <ActionIcon variant="subtle" aria-label={`${t('common.edit')}: ${item.nameEn}`} onClick={() => setEditing(item)}>
            <IconPencil size={16} />
          </ActionIcon>
        </Tooltip>
      ),
    },
  ];

  return (
    <>
      <PageHeader title={t(titleKey)} subtitle={logos ? t('lookups.logosSubtitle') : undefined}>
        <Button leftSection={<IconPlus size={16} />} onClick={() => setEditing('new')}>
          {t('common.add')}
        </Button>
      </PageHeader>
      {(items.data?.length ?? 0) > 8 && <FilterBar search={{ value: search, onChange: setSearch }} />}
      {items.isError ? (
        <ErrorCard message={items.error.message} onRetry={() => void items.refetch()} />
      ) : (
        <DataTable
          columns={columns}
          rows={rows}
          rowKey={(item) => item.id}
          onRowClick={setEditing}
          rowLabel={(item) => `${t('common.edit')}: ${item.nameEn}`}
          rowStyle={(item) => (item.isActive ? undefined : { opacity: 0.65 })}
          loading={items.isPending}
          minWidth={560}
          toolbar={
            items.data && (
              <Text size="sm" c="dimmed">
                {t('lookups.count', { count: items.data.length })}
              </Text>
            )
          }
          empty={
            <EmptyState
              title={t('common.empty')}
              action={
                term ? undefined : { label: t('common.add'), onClick: () => setEditing('new'), icon: <IconPlus size={16} /> }
              }
            />
          }
        />
      )}
      {editing && (
        <LookupForm
          endpoint={endpoint}
          item={editing === 'new' ? null : editing}
          logos={logos}
          onClose={() => setEditing(null)}
        />
      )}
    </>
  );
}

/** A colour sample for a vehicle colour name (nothing when the name is not a known colour). */
function Swatch({ nameEn }: { nameEn: string }) {
  const hex = colorSwatch(nameEn);
  return (
    <ColorSwatch
      color={hex ?? 'transparent'}
      size={22}
      radius="xl"
      withShadow={false}
      aria-hidden
      style={{ border: '1px solid var(--mantine-color-default-border)', visibility: hex ? 'visible' : 'hidden', flex: 'none' }}
    />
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
