import { ActionIcon, Button, Group, Modal, SimpleGrid, Stack, Switch, Table, Text, TextInput } from '@mantine/core';
import { useForm } from '@mantine/form';
import { IconArrowBackUp, IconEraser, IconPencil, IconPlus } from '@tabler/icons-react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { api } from '../api/client';
import type { ServiceArea, ServiceAreaBody } from '../api/types';
import { AreaShapes, BaseMap, PolygonEditor } from '../components/AreaMap';
import { PageHeader, QueryState, StatusBadge } from '../components/common';
import { notifyError, notifySaved } from '../lib/feedback';
import { formatDateTime, useLocalName } from '../lib/format';

const endpoint = '/admin/service-areas';

export function ServiceAreasPage() {
  const { t } = useTranslation();
  const localName = useLocalName();
  const areas = useQuery({ queryKey: [endpoint], queryFn: () => api.get<ServiceArea[]>(endpoint) });
  const [editing, setEditing] = useState<ServiceArea | 'new' | null>(null);

  return (
    <>
      <PageHeader title={t('nav.coverage')}>
        <Button leftSection={<IconPlus size={16} />} onClick={() => setEditing('new')}>
          {t('common.add')}
        </Button>
      </PageHeader>
      <QueryState query={areas}>
        {(data) => (
          <Stack>
            <BaseMap height={360}>
              <AreaShapes areas={data} label={localName} />
            </BaseMap>
            {data.length === 0 ? (
              <Text c="dimmed">{t('common.empty')}</Text>
            ) : (
              <Table striped highlightOnHover withTableBorder>
                <Table.Thead>
                  <Table.Tr>
                    <Table.Th>{t('common.name')}</Table.Th>
                    <Table.Th>{t('areas.updated')}</Table.Th>
                    <Table.Th>{t('common.status')}</Table.Th>
                    <Table.Th />
                  </Table.Tr>
                </Table.Thead>
                <Table.Tbody>
                  {data.map((area) => (
                    <Table.Tr key={area.id}>
                      <Table.Td>
                        <Text fw={500}>{localName(area)}</Text>
                        <Text size="xs" c="dimmed">
                          {t('areas.points', { count: area.boundary.length })}
                        </Text>
                      </Table.Td>
                      <Table.Td>{formatDateTime(area.updatedAt)}</Table.Td>
                      <Table.Td>
                        <StatusBadge active={area.isActive} />
                      </Table.Td>
                      <Table.Td>
                        <ActionIcon variant="subtle" aria-label={t('common.edit')} onClick={() => setEditing(area)}>
                          <IconPencil size={16} />
                        </ActionIcon>
                      </Table.Td>
                    </Table.Tr>
                  ))}
                </Table.Tbody>
              </Table>
            )}
          </Stack>
        )}
      </QueryState>
      {editing && (
        <AreaForm
          item={editing === 'new' ? null : editing}
          others={(areas.data ?? []).filter((a) => editing === 'new' || a.id !== editing.id)}
          onClose={() => setEditing(null)}
        />
      )}
    </>
  );
}

function AreaForm({ item, others, onClose }: { item: ServiceArea | null; others: ServiceArea[]; onClose: () => void }) {
  const { t } = useTranslation();
  const localName = useLocalName();
  const queryClient = useQueryClient();
  const form = useForm<ServiceAreaBody>({
    initialValues: {
      nameEn: item?.nameEn ?? '',
      nameAr: item?.nameAr ?? '',
      boundary: item?.boundary ?? [],
      isActive: item?.isActive ?? true,
    },
  });

  const save = useMutation({
    mutationFn: (values: ServiceAreaBody) => (item ? api.put(`${endpoint}/${item.id}`, values) : api.post(endpoint, values)),
    onSuccess: async () => {
      await queryClient.invalidateQueries({ queryKey: [endpoint] });
      notifySaved();
      onClose();
    },
    onError: notifyError,
  });

  const boundary = form.values.boundary;

  return (
    <Modal opened onClose={onClose} title={item ? t('areas.editTitle') : t('areas.newTitle')} size="80rem">
      <form onSubmit={form.onSubmit((values) => save.mutate(values))}>
        <Stack>
          <SimpleGrid cols={{ base: 1, sm: 2 }}>
            <TextInput label={t('common.nameAr')} dir="rtl" required {...form.getInputProps('nameAr')} />
            <TextInput label={t('common.nameEn')} dir="ltr" required {...form.getInputProps('nameEn')} />
          </SimpleGrid>
          <Group justify="space-between">
            <Text size="sm" c="dimmed">
              {t('areas.drawHint')} {others.length > 0 && t('areas.otherAreas')}
            </Text>
            <Group gap="xs">
              <Text size="sm">{t('areas.points', { count: boundary.length })}</Text>
              <Button
                size="xs"
                variant="default"
                leftSection={<IconArrowBackUp size={14} />}
                disabled={boundary.length === 0}
                onClick={() => form.setFieldValue('boundary', boundary.slice(0, -1))}
              >
                {t('areas.undo')}
              </Button>
              <Button
                size="xs"
                variant="default"
                color="red"
                leftSection={<IconEraser size={14} />}
                disabled={boundary.length === 0}
                onClick={() => form.setFieldValue('boundary', [])}
              >
                {t('areas.clear')}
              </Button>
            </Group>
          </Group>
          <PolygonEditor
            value={boundary}
            onChange={(points) => form.setFieldValue('boundary', points)}
            others={others}
            label={localName}
          />
          <Group justify="space-between">
            <Switch label={t('common.active')} {...form.getInputProps('isActive', { type: 'checkbox' })} />
            <Group>
              <Button variant="default" onClick={onClose}>
                {t('common.cancel')}
              </Button>
              <Button type="submit" loading={save.isPending} disabled={boundary.length < 3}>
                {t('common.save')}
              </Button>
            </Group>
          </Group>
        </Stack>
      </form>
    </Modal>
  );
}
