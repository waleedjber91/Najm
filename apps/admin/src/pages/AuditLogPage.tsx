import { Badge, Code, Group, Pagination, Select, Spoiler, Table, Text, TextInput } from '@mantine/core';
import { DatePickerInput } from '@mantine/dates';
import { useDebouncedValue } from '@mantine/hooks';
import { IconSearch } from '@tabler/icons-react';
import { useQuery } from '@tanstack/react-query';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { api, query } from '../api/client';
import type { AuditPage } from '../api/types';
import { PageHeader, QueryState } from '../components/common';
import { formatDateTime } from '../lib/format';

const pageSize = 50;
const methodColor: Record<string, string> = { POST: 'green', PUT: 'blue', PATCH: 'blue', DELETE: 'red' };

function prettyJson(text: string | null) {
  if (!text) return '';
  try {
    return JSON.stringify(JSON.parse(text), null, 2);
  } catch {
    return text;
  }
}

/** Read-only list of every admin change, newest first. */
export function AuditLogPage() {
  const { t } = useTranslation();
  const [range, setRange] = useState<[string | null, string | null]>([null, null]);
  const [entityType, setEntityType] = useState<string | null>(null);
  const [search, setSearch] = useState('');
  const [debounced] = useDebouncedValue(search.trim(), 300);
  const [page, setPage] = useState(1);

  const types = useQuery({ queryKey: ['/admin/audit-events/entity-types'], queryFn: () => api.get<string[]>('/admin/audit-events/entity-types') });
  const url = `/admin/audit-events${query({ from: range[0], to: range[1] ?? range[0], entityType, search: debounced, page, pageSize })}`;
  const events = useQuery({ queryKey: ['/admin/audit-events', url], queryFn: () => api.get<AuditPage>(url) });

  return (
    <>
      <PageHeader title={t('audit.title')} />
      <Text c="dimmed" size="sm" mb="md">
        {t('audit.hint')}
      </Text>
      <Group align="flex-end" mb="md">
        <DatePickerInput
          type="range"
          label={t('bookings.dates')}
          value={range}
          onChange={(v) => {
            setRange(v);
            setPage(1);
          }}
          allowSingleDateInRange
          clearable
          placeholder={t('common.all')}
          w={300}
        />
        <Select
          label={t('audit.entityType')}
          data={types.data ?? []}
          value={entityType}
          onChange={(v) => {
            setEntityType(v);
            setPage(1);
          }}
          clearable
          searchable
          placeholder={t('common.all')}
          w={200}
        />
        <TextInput
          label={t('common.search')}
          placeholder={t('audit.searchHint')}
          leftSection={<IconSearch size={16} />}
          value={search}
          onChange={(e) => {
            setSearch(e.currentTarget.value);
            setPage(1);
          }}
          w={300}
        />
      </Group>

      <QueryState query={events} isEmpty={(d) => d.items.length === 0}>
        {(data) => (
          <>
            <Table.ScrollContainer minWidth={900}>
              <Table verticalSpacing="xs">
                <Table.Thead>
                  <Table.Tr>
                    <Table.Th>{t('audit.when')}</Table.Th>
                    <Table.Th>{t('audit.who')}</Table.Th>
                    <Table.Th>{t('audit.action')}</Table.Th>
                    <Table.Th>{t('audit.record')}</Table.Th>
                    <Table.Th>{t('audit.reason')}</Table.Th>
                    <Table.Th>{t('audit.details')}</Table.Th>
                  </Table.Tr>
                </Table.Thead>
                <Table.Tbody>
                  {data.items.map((e) => (
                    <Table.Tr key={e.id}>
                      <Table.Td style={{ whiteSpace: 'nowrap' }}>{formatDateTime(e.occurredAt)}</Table.Td>
                      <Table.Td dir="ltr">{e.actorMobile ?? '—'}</Table.Td>
                      <Table.Td>
                        <Group gap={6} wrap="nowrap">
                          <Badge size="xs" variant="light" color={methodColor[e.method] ?? 'gray'}>
                            {e.method}
                          </Badge>
                          <Text size="sm">{e.action}</Text>
                        </Group>
                        <Text size="xs" c="dimmed" ff="monospace" dir="ltr">
                          {e.path}
                        </Text>
                      </Table.Td>
                      <Table.Td>
                        <Text size="xs" ff="monospace" dir="ltr">
                          {e.entityId ?? '—'}
                        </Text>
                      </Table.Td>
                      <Table.Td>{e.reason ?? '—'}</Table.Td>
                      <Table.Td maw={360}>
                        {e.details && (
                          <Spoiler maxHeight={0} showLabel={t('audit.showDetails')} hideLabel={t('common.cancel')}>
                            <Code block dir="ltr">
                              {prettyJson(e.details)}
                            </Code>
                          </Spoiler>
                        )}
                      </Table.Td>
                    </Table.Tr>
                  ))}
                </Table.Tbody>
              </Table>
            </Table.ScrollContainer>
            {data.total > pageSize && (
              <Pagination mt="md" total={Math.ceil(data.total / pageSize)} value={page} onChange={setPage} />
            )}
          </>
        )}
      </QueryState>
    </>
  );
}
