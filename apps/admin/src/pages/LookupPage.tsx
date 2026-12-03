import { ActionIcon, Button, Group, Modal, NumberInput, Stack, Switch, Table, TextInput } from '@mantine/core';
import { useForm } from '@mantine/form';
import { IconPencil, IconPlus } from '@tabler/icons-react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { api } from '../api/client';
import type { Lookup, LookupBody } from '../api/types';
import { PageHeader, QueryState, StatusBadge } from '../components/common';
import { notifyError, notifySaved } from '../lib/feedback';

/** Generic list for simple bilingual lookups: service categories, vehicle categories, makes, colors. */
export function LookupPage({ endpoint, titleKey }: { endpoint: string; titleKey: string }) {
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
      {editing && <LookupForm endpoint={endpoint} item={editing === 'new' ? null : editing} onClose={() => setEditing(null)} />}
    </>
  );
}

export function LookupForm({
  endpoint,
  item,
  onClose,
  extra,
  invalidate,
}: {
  endpoint: string;
  item: Lookup | null;
  onClose: () => void;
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

  const save = useMutation({
    mutationFn: (values: LookupBody) =>
      item ? api.put(`${endpoint}/${item.id}`, { ...values, ...extra }) : api.post(endpoint, { ...values, ...extra }),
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
