import {
  ActionIcon,
  Button,
  Divider,
  Group,
  Modal,
  NumberInput,
  Select,
  SimpleGrid,
  Stack,
  Switch,
  Text,
  Box,
  Card,
  Center,
  Chip,
  Image,
  TextInput,
  Textarea,
} from '@mantine/core';
import { useForm } from '@mantine/form';
import { IconCheck, IconPackage, IconPencil, IconPlus, IconSparkles, IconTrash } from '@tabler/icons-react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { api } from '../api/client';
import type { Lookup, Package, PackageBody } from '../api/types';
import { EmptyState, ErrorCard, LoadingSkeleton, PageHeader, StatusBadge } from '../components/ui';
import { PriceChips, PricesEditor } from '../components/PricesEditor';
import { notifyError, notifySaved } from '../lib/feedback';
import { useLocalName } from '../lib/format';

const endpoint = '/admin/catalog/packages';

export function PackagesPage() {
  const { t } = useTranslation();
  const localName = useLocalName();
  const packages = useQuery({ queryKey: [endpoint], queryFn: () => api.get<Package[]>(endpoint) });
  const categories = useQuery({
    queryKey: ['/admin/catalog/categories'],
    queryFn: () => api.get<Lookup[]>('/admin/catalog/categories'),
  });
  const [categoryFilter, setCategoryFilter] = useState<string | null>(null);
  const [editing, setEditing] = useState<Package | 'new' | null>(null);
  const categoryName = (id: string) => localName(categories.data?.find((c) => c.id === id));
  const shown = (packages.data ?? []).filter((p) => !categoryFilter || p.categoryId === categoryFilter);

  return (
    <>
      <PageHeader title={t('nav.packages')} subtitle={t('catalog.packagesSubtitle')}>
        <Button leftSection={<IconPlus size={16} />} onClick={() => setEditing('new')}>
          {t('common.add')}
        </Button>
      </PageHeader>
      {(categories.data?.length ?? 0) > 1 && (
        <Chip.Group
          multiple={false}
          value={categoryFilter ?? 'all'}
          onChange={(v) => setCategoryFilter(v === 'all' ? null : (v as string))}
        >
          <Group gap={6} mb="md">
            <Chip value="all" size="sm" variant="light">
              {t('common.all')}
            </Chip>
            {(categories.data ?? []).map((c) => (
              <Chip key={c.id} value={c.id} size="sm" variant="light">
                {localName(c)}
              </Chip>
            ))}
          </Group>
        </Chip.Group>
      )}
      {packages.isError ? (
        <ErrorCard message={packages.error.message} onRetry={() => void packages.refetch()} />
      ) : packages.isPending ? (
        <LoadingSkeleton kind="cards" />
      ) : shown.length === 0 ? (
        <Card>
          <EmptyState
            icon={<IconPackage size={28} />}
            title={t('catalog.noPackages')}
            action={{ label: t('common.add'), onClick: () => setEditing('new'), icon: <IconPlus size={16} /> }}
          />
        </Card>
      ) : (
        <SimpleGrid cols={{ base: 1, sm: 2, lg: 3 }} spacing="md">
          {shown.map((item) => (
            <CatalogCard
              key={item.id}
              name={localName(item)}
              description={localName({ nameEn: item.descriptionEn ?? '', nameAr: item.descriptionAr ?? '' })}
              imageUrl={item.imageUrl}
              badge={categoryName(item.categoryId)}
              active={item.isActive}
              features={item.features.map((f) => localName({ nameEn: f.en, nameAr: f.ar }))}
              prices={item.prices}
              onEdit={() => setEditing(item)}
            />
          ))}
        </SimpleGrid>
      )}
      {editing && (
        <PackageForm
          item={editing === 'new' ? null : editing}
          categories={categories.data ?? []}
          onClose={() => setEditing(null)}
        />
      )}
    </>
  );
}

/** A package or extra as a card: picture, name, status, features and the price per vehicle category. */
export function CatalogCard({
  name,
  description,
  imageUrl,
  badge,
  active,
  features = [],
  prices,
  onEdit,
}: {
  name: string;
  description?: string;
  imageUrl?: string | null;
  badge?: string;
  active: boolean;
  features?: string[];
  prices: Package['prices'];
  onEdit: () => void;
}) {
  const { t } = useTranslation();
  return (
    <Card padding="md" style={{ display: 'flex', flexDirection: 'column', opacity: active ? 1 : 0.75 }}>
      <Card.Section>
        {imageUrl ? (
          <Image src={imageUrl} h={140} alt="" />
        ) : (
          <Center h={96} style={{ background: 'var(--mantine-primary-color-light)' }}>
            <IconSparkles size={36} color="var(--mantine-primary-color-light-color)" aria-hidden />
          </Center>
        )}
      </Card.Section>
      <Group justify="space-between" mt="md" wrap="nowrap" align="flex-start">
        <Stack gap={2} style={{ minWidth: 0 }}>
          <Text fw={700} size="lg" lineClamp={1}>
            {name}
          </Text>
          {badge && (
            <Text size="xs" c="dimmed">
              {badge}
            </Text>
          )}
        </Stack>
        <StatusBadge active={active} />
      </Group>
      {description && (
        <Text size="sm" c="dimmed" mt="xs" lineClamp={2}>
          {description}
        </Text>
      )}
      {features.length > 0 && (
        <Stack gap={4} mt="sm">
          {features.slice(0, 4).map((f, i) => (
            <Group key={i} gap={6} wrap="nowrap">
              <IconCheck size={14} color="var(--mantine-color-green-filled)" aria-hidden style={{ flex: 'none' }} />
              <Text size="sm" lineClamp={1}>
                {f}
              </Text>
            </Group>
          ))}
          {features.length > 4 && (
            <Text size="xs" c="dimmed">
              {t('catalog.moreFeatures', { count: features.length - 4 })}
            </Text>
          )}
        </Stack>
      )}
      <Box mt="md" pt="sm" style={{ borderTop: '1px solid var(--app-border)', marginTop: 'auto' }}>
        <PriceChips prices={prices} />
      </Box>
      <Button variant="light" mt="md" leftSection={<IconPencil size={16} />} onClick={onEdit} fullWidth>
        {t('common.edit')}
      </Button>
    </Card>
  );
}

function PackageForm({ item, categories, onClose }: { item: Package | null; categories: Lookup[]; onClose: () => void }) {
  const { t } = useTranslation();
  const localName = useLocalName();
  const queryClient = useQueryClient();
  const form = useForm<PackageBody>({
    initialValues: {
      categoryId: item?.categoryId ?? categories[0]?.id ?? '',
      nameEn: item?.nameEn ?? '',
      nameAr: item?.nameAr ?? '',
      descriptionEn: item?.descriptionEn ?? '',
      descriptionAr: item?.descriptionAr ?? '',
      imageUrl: item?.imageUrl ?? '',
      features: item?.features ?? [],
      prices: item?.prices ?? [],
      sortOrder: item?.sortOrder ?? 0,
      isActive: item?.isActive ?? true,
    },
  });

  const save = useMutation({
    mutationFn: (values: PackageBody) => {
      const body = {
        ...values,
        descriptionEn: values.descriptionEn || null,
        descriptionAr: values.descriptionAr || null,
        imageUrl: values.imageUrl || null,
      };
      return item ? api.put(`${endpoint}/${item.id}`, body) : api.post(endpoint, body);
    },
    onSuccess: async () => {
      await queryClient.invalidateQueries({ queryKey: [endpoint] });
      notifySaved();
      onClose();
    },
    onError: notifyError,
  });

  const features = form.values.features;

  return (
    <Modal opened onClose={onClose} title={item ? t('catalog.editPackage') : t('catalog.newPackage')} size="xl">
      <form onSubmit={form.onSubmit((values) => save.mutate(values))}>
        <Stack>
          <Select
            label={t('catalog.category')}
            data={categories.map((c) => ({ value: c.id, label: localName(c) }))}
            required
            {...form.getInputProps('categoryId')}
          />
          <SimpleGrid cols={{ base: 1, sm: 2 }}>
            <TextInput label={t('common.nameAr')} dir="rtl" required {...form.getInputProps('nameAr')} />
            <TextInput label={t('common.nameEn')} dir="ltr" required {...form.getInputProps('nameEn')} />
            <Textarea label={t('common.descriptionAr')} dir="rtl" autosize minRows={2} {...form.getInputProps('descriptionAr')} />
            <Textarea label={t('common.descriptionEn')} dir="ltr" autosize minRows={2} {...form.getInputProps('descriptionEn')} />
          </SimpleGrid>
          <TextInput label={t('catalog.imageUrl')} dir="ltr" placeholder="https://…" {...form.getInputProps('imageUrl')} />

          <Divider />
          <PricesEditor value={form.values.prices} onChange={(prices) => form.setFieldValue('prices', prices)} />

          <Divider />
          <Text fw={500} size="sm">
            {t('catalog.features')}
          </Text>
          {features.map((_, index) => (
            <Group key={index} wrap="nowrap" align="flex-end">
              <TextInput
                placeholder={t('catalog.featureAr')}
                dir="rtl"
                style={{ flex: 1 }}
                {...form.getInputProps(`features.${index}.ar`)}
              />
              <TextInput
                placeholder={t('catalog.featureEn')}
                dir="ltr"
                style={{ flex: 1 }}
                {...form.getInputProps(`features.${index}.en`)}
              />
              <ActionIcon
                variant="subtle"
                color="red"
                mb={6}
                aria-label={t('common.remove')}
                onClick={() => form.removeListItem('features', index)}
              >
                <IconTrash size={16} />
              </ActionIcon>
            </Group>
          ))}
          <Group>
            <Button
              variant="light"
              size="xs"
              leftSection={<IconPlus size={14} />}
              onClick={() => form.insertListItem('features', { en: '', ar: '' })}
            >
              {t('catalog.addFeature')}
            </Button>
          </Group>

          <Divider />
          <Group>
            <NumberInput label={t('common.sortOrder')} allowDecimal={false} w={140} {...form.getInputProps('sortOrder')} />
            <Switch mt="lg" label={t('common.active')} {...form.getInputProps('isActive', { type: 'checkbox' })} />
          </Group>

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
