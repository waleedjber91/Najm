import { ActionIcon, Button, Select, Table, Text } from '@mantine/core';
import { IconPencil, IconPlus } from '@tabler/icons-react';
import { useQuery } from '@tanstack/react-query';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { api, query } from '../api/client';
import type { Lookup, VehicleModel } from '../api/types';
import { PageHeader, QueryState, StatusBadge } from '../components/common';
import { useLocalName } from '../lib/format';
import { LookupForm } from './LookupPage';

export function VehicleModelsPage() {
  const { t } = useTranslation();
  const localName = useLocalName();
  const makes = useQuery({ queryKey: ['/admin/vehicle-makes'], queryFn: () => api.get<Lookup[]>('/admin/vehicle-makes') });
  const [makeId, setMakeId] = useState<string | null>(null);
  const models = useQuery({
    queryKey: ['/admin/vehicle-models', makeId],
    queryFn: () => api.get<VehicleModel[]>(`/admin/vehicle-models${query({ makeId })}`),
    enabled: !!makeId,
  });
  const [editing, setEditing] = useState<VehicleModel | 'new' | null>(null);

  return (
    <>
      <PageHeader title={t('nav.models')}>
        <Select
          placeholder={t('models.make')}
          data={(makes.data ?? []).map((m) => ({ value: m.id, label: localName(m) }))}
          value={makeId}
          onChange={setMakeId}
          searchable
          w={220}
        />
        <Button leftSection={<IconPlus size={16} />} disabled={!makeId} onClick={() => setEditing('new')}>
          {t('common.add')}
        </Button>
      </PageHeader>

      {!makeId ? (
        <Text c="dimmed">{t('models.selectMake')}</Text>
      ) : (
        <QueryState query={models} isEmpty={(d) => d.length === 0}>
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
      )}

      {editing && makeId && (
        <LookupForm
          endpoint="/admin/vehicle-models"
          item={editing === 'new' ? null : editing}
          extra={{ makeId }}
          invalidate={['/admin/vehicle-models']}
          onClose={() => setEditing(null)}
        />
      )}
    </>
  );
}
