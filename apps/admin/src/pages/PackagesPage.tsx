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
  Table,
  Text,
  TextInput,
  Textarea,
} from '@mantine/core';
import { useForm } from '@mantine/form';
import { IconPencil, IconPlus, IconTrash } from '@tabler/icons-react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { api } from '../api/client';
import type { Lookup, Package, PackageBody } from '../api/types';
import { PageHeader, QueryState, StatusBadge } from '../components/common';
import { PriceRange, PricesEditor } from '../components/PricesEditor';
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

  return (
    <>
      <PageHeader title={t('nav.packages')}>
        <Select
          placeholder={t('catalog.category')}
          data={(categories.data ?? []).map((c) => ({ value: c.id, label: localName(c) }))}
          value={categoryFilter}
          onChange={setCategoryFilter}
          clearable
          w={200}
        />
        <Button leftSection={<IconPlus size={16} />} onClick={() => setEditing('new')}>
          {t('common.add')}
        </Button>
      </PageHeader>
      <QueryState query={packages} isEmpty={(d) => d.length === 0}>
        {(data) => (
          <Table striped highlightOnHover withTableBorder>
            <Table.Thead>
              <Table.Tr>
                <Table.Th>{t('common.name')}</Table.Th>
                <Table.Th>{t('catalog.category')}</Table.Th>
                <Table.Th>{t('catalog.price')}</Table.Th>
                <Table.Th>{t('common.status')}</Table.Th>
                <Table.Th />
              </Table.Tr>
            </Table.Thead>
            <Table.Tbody>
              {data
                .filter((p) => !categoryFilter || p.categoryId === categoryFilter)
                .map((item) => (
                  <Table.Tr key={item.id}>
                    <Table.Td>
                      <Text fw={500}>{localName(item)}</Text>
                      <Text size="xs" c="dimmed">
                        {item.features.length > 0 && `${item.features.length} ${t('catalog.features')}`}
                      </Text>
                    </Table.Td>
                    <Table.Td>{categoryName(item.categoryId)}</Table.Td>
                    <Table.Td>
                      <PriceRange prices={item.prices} />
                    </Table.Td>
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
        <PackageForm
          item={editing === 'new' ? null : editing}
          categories={categories.data ?? []}
          onClose={() => setEditing(null)}
        />
      )}
    </>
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
              <ActionIcon variant="subtle" color="red" mb={6} aria-label={t('common.remove')} onClick={() => form.removeListItem('features', index)}>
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
