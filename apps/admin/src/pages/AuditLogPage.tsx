import {
  Anchor,
  Badge,
  Card,
  Code,
  Collapse,
  Group,
  Pagination,
  Select,
  Stack,
  Text,
  ThemeIcon,
  Timeline,
  VisuallyHidden,
} from '@mantine/core';
import { DatePickerInput } from '@mantine/dates';
import { useDebouncedValue, useDisclosure } from '@mantine/hooks';
import { IconChevronDown, IconEdit, IconHistoryOff, IconPlus, IconQuote, IconTrash, IconUser } from '@tabler/icons-react';
import { keepPreviousData, useQuery } from '@tanstack/react-query';
import dayjs from 'dayjs';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { api, query } from '../api/client';
import type { AuditEvent, AuditPage } from '../api/types';
import { EmptyState, ErrorCard, FilterBar, LoadingSkeleton, PageHeader, type ActiveFilter } from '../components/ui';
import { formatDate, formatTime, inBusinessTime } from '../lib/format';

const pageSize = 50;
const methodStyle: Record<string, { color: string; icon: typeof IconPlus }> = {
  POST: { color: 'green', icon: IconPlus },
  PUT: { color: 'blue', icon: IconEdit },
  PATCH: { color: 'blue', icon: IconEdit },
  DELETE: { color: 'red', icon: IconTrash },
};

function prettyJson(text: string | null) {
  if (!text) return '';
  try {
    return JSON.stringify(JSON.parse(text), null, 2);
  } catch {
    return text;
  }
}

/** Read-only feed of every admin change, newest first, grouped by day. */
export function AuditLogPage() {
  const { t } = useTranslation();
  const [range, setRange] = useState<[string | null, string | null]>([null, null]);
  const [entityType, setEntityType] = useState<string | null>(null);
  const [search, setSearch] = useState('');
  const [debounced] = useDebouncedValue(search.trim(), 300);
  const [page, setPage] = useState(1);

  const types = useQuery({
    queryKey: ['/admin/audit-events/entity-types'],
    queryFn: () => api.get<string[]>('/admin/audit-events/entity-types'),
  });
  const url = `/admin/audit-events${query({ from: range[0], to: range[1] ?? range[0], entityType, search: debounced, page, pageSize })}`;
  const events = useQuery({
    queryKey: ['/admin/audit-events', url],
    queryFn: () => api.get<AuditPage>(url),
    placeholderData: keepPreviousData,
  });

  const active: ActiveFilter[] = [
    ...(range[0]
      ? [
          {
            key: 'dates',
            label: range[1] && range[1] !== range[0] ? `${formatDate(range[0])} – ${formatDate(range[1])}` : formatDate(range[0]),
            onRemove: () => {
              setRange([null, null]);
              setPage(1);
            },
          },
        ]
      : []),
    ...(entityType
      ? [
          {
            key: 'type',
            label: entityType,
            onRemove: () => {
              setEntityType(null);
              setPage(1);
            },
          },
        ]
      : []),
  ];

  // Group the page by business day, keeping the newest-first order.
  const days: { day: string; items: AuditEvent[] }[] = [];
  for (const e of events.data?.items ?? []) {
    const day = inBusinessTime(e.occurredAt).format('YYYY-MM-DD');
    const last = days[days.length - 1];
    if (last?.day === day) last.items.push(e);
    else days.push({ day, items: [e] });
  }

  return (
    <>
      <PageHeader title={t('audit.title')} subtitle={t('audit.hint')} />
      <FilterBar
        search={{
          value: search,
          placeholder: t('audit.searchHint'),
          onChange: (v) => {
            setSearch(v);
            setPage(1);
          },
        }}
        active={active}
        onClearAll={() => {
          setRange([null, null]);
          setEntityType(null);
          setSearch('');
          setPage(1);
        }}
      >
        <DatePickerInput
          type="range"
          valueFormat="D MMM YYYY"
          aria-label={t('bookings.dates')}
          placeholder={t('bookings.dates')}
          value={range}
          onChange={(v) => {
            setRange(v);
            setPage(1);
          }}
          allowSingleDateInRange
          clearable
          w={240}
        />
        <Select
          aria-label={t('audit.entityType')}
          data={types.data ?? []}
          value={entityType}
          onChange={(v) => {
            setEntityType(v);
            setPage(1);
          }}
          clearable
          searchable
          placeholder={`${t('audit.entityType')}: ${t('common.all')}`}
          w={200}
        />
      </FilterBar>

      {events.isError ? (
        <ErrorCard message={events.error.message} onRetry={() => void events.refetch()} />
      ) : !events.data ? (
        <LoadingSkeleton kind="lines" />
      ) : days.length === 0 ? (
        <EmptyState icon={<IconHistoryOff size={28} />} title={t('audit.none')} />
      ) : (
        <Stack gap="md" style={{ opacity: events.isPlaceholderData ? 0.6 : 1 }}>
          <Text size="sm" c="dimmed">
            {t('audit.count', { count: events.data.total })}
          </Text>
          {days.map((d) => (
            <Card key={d.day} p="lg">
              <Text fw={700} mb="md">
                {dayjs(d.day).format('dddd D MMMM YYYY')}
              </Text>
              <Timeline bulletSize={26} lineWidth={2}>
                {d.items.map((e) => (
                  <Timeline.Item key={e.id} bullet={<MethodIcon method={e.method} />}>
                    <AuditEntry event={e} />
                  </Timeline.Item>
                ))}
              </Timeline>
            </Card>
          ))}
          {events.data.total > pageSize && (
            <Group justify="center">
              <Pagination total={Math.ceil(events.data.total / pageSize)} value={page} onChange={setPage} />
            </Group>
          )}
        </Stack>
      )}
    </>
  );
}

function MethodIcon({ method }: { method: string }) {
  const style = methodStyle[method] ?? { color: 'gray', icon: IconEdit };
  const Icon = style.icon;
  return (
    <ThemeIcon variant="light" color={style.color} radius="xl" size={26}>
      <Icon size={14} />
    </ThemeIcon>
  );
}

function AuditEntry({ event: e }: { event: AuditEvent }) {
  const { t } = useTranslation();
  const [open, { toggle }] = useDisclosure(false);
  const failed = e.statusCode >= 400;
  return (
    <Stack gap={2} pb={2}>
      <Group gap="xs" wrap="wrap">
        <Text fw={600} size="sm">
          {e.action}
        </Text>
        <Badge size="xs" variant="default">
          {e.entityType}
        </Badge>
        {failed && (
          <Badge size="xs" color="red">
            {e.statusCode}
          </Badge>
        )}
        <Text size="xs" c="dimmed" ms="auto" className="tabular" dir="ltr">
          {formatTime(e.occurredAt)}
        </Text>
      </Group>
      <Group gap="md" wrap="wrap">
        <Group gap={4} wrap="nowrap">
          <IconUser size={13} color="var(--mantine-color-dimmed)" aria-hidden />
          <Text size="xs" c="dimmed">
            <VisuallyHidden>{t('audit.who')}: </VisuallyHidden>
            <span dir="ltr">{e.actorMobile ?? '—'}</span>
          </Text>
        </Group>
        <Text size="xs" c="dimmed" ff="var(--app-mono)" dir="ltr">
          {e.method} {e.path}
        </Text>
        {e.details && (
          <Anchor component="button" type="button" size="xs" onClick={toggle} aria-expanded={open}>
            <Group gap={2} wrap="nowrap">
              {t('audit.showDetails')}
              <IconChevronDown
                size={12}
                style={{ transform: open ? 'rotate(180deg)' : undefined, transition: 'transform 150ms' }}
              />
            </Group>
          </Anchor>
        )}
      </Group>
      {e.reason && (
        <Group
          gap={6}
          wrap="nowrap"
          align="flex-start"
          p="xs"
          bg="var(--app-surface-muted)"
          style={{ borderRadius: 'var(--mantine-radius-sm)' }}
        >
          <IconQuote size={14} color="var(--mantine-color-dimmed)" aria-hidden style={{ flex: 'none', marginTop: 3 }} />
          <Text size="sm">
            <VisuallyHidden>{t('audit.reason')}: </VisuallyHidden>
            {e.reason}
          </Text>
        </Group>
      )}
      {e.details && (
        <Collapse expanded={open}>
          <Code block dir="ltr" mt={2} mah={320} style={{ overflow: 'auto' }}>
            {prettyJson(e.details)}
          </Code>
        </Collapse>
      )}
    </Stack>
  );
}
