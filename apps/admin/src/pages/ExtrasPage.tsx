import { ActionIcon, Button, Divider, Group, Modal, NumberInput, SimpleGrid, Stack, Switch, Table, TextInput, Textarea } from '@mantine/core';
import { useForm } from '@mantine/form';
import { IconPencil, IconPlus } from '@tabler/icons-react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { api } from '../api/client';
import type { Extra, ExtraBody } from '../api/types';
import { PageHeader, QueryState, StatusBadge } from '../components/common';
import { PriceRange, PricesEditor } from '../components/PricesEditor';
import { notifyError, notifySaved } from '../lib/feedback';
import { useLocalName } from '../lib/format';

const endpoint = '/admin/catalog/extras';

export function ExtrasPage() {
  const { t } = useTranslation();
  const localName = useLocalName();
  const extras = useQuery({ queryKey: [endpoint], queryFn: () => api.get<Extra[]>(endpoint) });
  const [editing, setEditing] = useState<Extra | 'new' | null>(null);

  return (
    <>
      <PageHeader title={t('nav.extras')}>
        <Button leftSection={<IconPlus size={16} />} onClick={() => setEditing('new')}>
          {t('common.add')}
        </Button>
      </PageHeader>
      <QueryState query={extras} isEmpty={(d) => d.length === 0}>
        {(data) => (
          <Table striped highlightOnHover withTableBorder>
            <Table.Thead>
              <Table.Tr>
                <Table.Th>{t('common.name')}</Table.Th>
                <Table.Th>{t('catalog.price')}</Table.Th>
                <Table.Th>{t('common.status')}</Table.Th>
                <Table.Th />
              </Table.Tr>
            </Table.Thead>
            <Table.Tbody>
              {data.map((item) => (
                <Table.Tr key={item.id}>
                  <Table.Td>{localName(item)}</Table.Td>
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
      {editing && <ExtraForm item={editing === 'new' ? null : editing} onClose={() => setEditing(null)} />}
    </>
  );
}

function ExtraForm({ item, onClose }: { item: Extra | null; onClose: () => void }) {
  const { t } = useTranslation();
  const queryClient = useQueryClient();
  const form = useForm<ExtraBody>({
    initialValues: {
      nameEn: item?.nameEn ?? '',
      nameAr: item?.nameAr ?? '',
      descriptionEn: item?.descriptionEn ?? '',
      descriptionAr: item?.descriptionAr ?? '',
      prices: item?.prices ?? [],
      sortOrder: item?.sortOrder ?? 0,
      isActive: item?.isActive ?? true,
    },
  });

  const save = useMutation({
    mutationFn: (values: ExtraBody) => {
      const body = { ...values, descriptionEn: values.descriptionEn || null, descriptionAr: values.descriptionAr || null };
      return item ? api.put(`${endpoint}/${item.id}`, body) : api.post(endpoint, body);
    },
    onSuccess: async () => {
      await queryClient.invalidateQueries({ queryKey: [endpoint] });
      notifySaved();
      onClose();
    },
    onError: notifyError,
  });

  return (
    <Modal opened onClose={onClose} title={item ? t('catalog.editExtra') : t('catalog.newExtra')} size="xl">
      <form onSubmit={form.onSubmit((values) => save.mutate(values))}>
        <Stack>
          <SimpleGrid cols={{ base: 1, sm: 2 }}>
            <TextInput label={t('common.nameAr')} dir="rtl" required {...form.getInputProps('nameAr')} />
            <TextInput label={t('common.nameEn')} dir="ltr" required {...form.getInputProps('nameEn')} />
            <Textarea label={t('common.descriptionAr')} dir="rtl" autosize minRows={2} {...form.getInputProps('descriptionAr')} />
            <Textarea label={t('common.descriptionEn')} dir="ltr" autosize minRows={2} {...form.getInputProps('descriptionEn')} />
          </SimpleGrid>
          <Divider />
          <PricesEditor value={form.values.prices} onChange={(prices) => form.setFieldValue('prices', prices)} />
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
