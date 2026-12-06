import { ActionIcon, Card, Group, Pagination, Skeleton, Table, Text, Tooltip, type MantineSpacing } from '@mantine/core';
import { useLocalStorage, useMediaQuery } from '@mantine/hooks';
import { IconBaselineDensityLarge, IconBaselineDensityMedium } from '@tabler/icons-react';
import type { CSSProperties, ReactNode } from 'react';
import { useTranslation } from 'react-i18next';
import classes from './DataTable.module.css';
import { EmptyState } from './EmptyState';

export interface Column<T> {
  key: string;
  header: ReactNode;
  render: (row: T) => ReactNode;
  /** Numbers and money go to the end side. */
  align?: 'start' | 'end' | 'center';
  width?: number | string;
  nowrap?: boolean;
}

export interface TablePaging {
  page: number;
  pageSize: number;
  total: number;
  onChange: (page: number) => void;
}

/**
 * Mantine Table with the admin's conventions: sticky header, density toggle (remembered), skeleton rows while
 * loading, an empty state, keyboard-reachable clickable rows, end-aligned numbers and "1–20 of 134" paging.
 */
export function DataTable<T>({
  columns,
  rows,
  rowKey,
  onRowClick,
  rowLabel,
  rowStyle,
  loading = false,
  empty,
  paging,
  minWidth = 720,
  toolbar,
  bare = false,
}: {
  columns: Column<T>[];
  rows: T[] | undefined;
  rowKey: (row: T) => string;
  onRowClick?: (row: T) => void;
  /** Screen-reader name of a clickable row (e.g. "Open booking K7M2"). */
  rowLabel?: (row: T) => string;
  rowStyle?: (row: T) => CSSProperties | undefined;
  loading?: boolean;
  empty?: ReactNode;
  paging?: TablePaging;
  minWidth?: number;
  /** Shown above the table, before the density toggle. */
  toolbar?: ReactNode;
  /** No card around the table (when it already sits in one). */
  bare?: boolean;
}) {
  const { t } = useTranslation();
  const [density, setDensity] = useLocalStorage<'comfortable' | 'compact'>({
    key: 'admin.tableDensity',
    defaultValue: 'comfortable',
  });
  // Same breakpoint as DataTable.module.css: below it the table scrolls in its own box, so no sticky header.
  const wide = useMediaQuery('(min-width: 90em)');
  const spacing: MantineSpacing = density === 'compact' ? 6 : 'sm';
  const textAlign = (align: Column<T>['align']) => (align === 'end' ? 'end' : align === 'center' ? 'center' : 'start');

  const table = (
    <div className={classes.scroll}>
      <Table
        miw={minWidth}
        verticalSpacing={spacing}
        stickyHeader={wide}
        stickyHeaderOffset="var(--app-shell-header-offset, 0px)"
        fz={density === 'compact' ? 'xs' : 'sm'}
      >
        <Table.Thead className={classes.head}>
          <Table.Tr>
            {columns.map((c) => (
              <Table.Th key={c.key} w={c.width} style={{ textAlign: textAlign(c.align) }}>
                {c.header}
              </Table.Th>
            ))}
          </Table.Tr>
        </Table.Thead>
        <Table.Tbody>
          {loading || !rows
            ? Array.from({ length: 6 }, (_, i) => (
                <Table.Tr key={i}>
                  {columns.map((c) => (
                    <Table.Td key={c.key}>
                      <Skeleton h={12} radius="sm" w={c.align === 'end' ? '50%' : '80%'} ms={c.align === 'end' ? 'auto' : undefined} />
                    </Table.Td>
                  ))}
                </Table.Tr>
              ))
            : rows.map((row) => (
                <Table.Tr
                  key={rowKey(row)}
                  className={onRowClick ? classes.row : undefined}
                  style={rowStyle?.(row)}
                  tabIndex={onRowClick ? 0 : undefined}
                  aria-label={onRowClick ? rowLabel?.(row) : undefined}
                  onClick={
                    onRowClick
                      ? (e) => {
                          // Links and buttons inside the row keep their own behaviour.
                          if ((e.target as HTMLElement).closest('a, button, input, [role="button"]')) return;
                          onRowClick(row);
                        }
                      : undefined
                  }
                  onKeyDown={
                    onRowClick
                      ? (e) => {
                          if (e.target === e.currentTarget && (e.key === 'Enter' || e.key === ' ')) {
                            e.preventDefault();
                            onRowClick(row);
                          }
                        }
                      : undefined
                  }
                >
                  {columns.map((c) => (
                    <Table.Td
                      key={c.key}
                      style={{ textAlign: textAlign(c.align), whiteSpace: c.nowrap ? 'nowrap' : undefined }}
                    >
                      {c.render(row)}
                    </Table.Td>
                  ))}
                </Table.Tr>
              ))}
        </Table.Tbody>
      </Table>
      {!loading && rows && rows.length === 0 && (empty ?? <EmptyState title={t('common.empty')} compact />)}
    </div>
  );

  const from = paging ? Math.min(paging.total, (paging.page - 1) * paging.pageSize + 1) : 0;
  const to = paging ? Math.min(paging.total, paging.page * paging.pageSize) : 0;
  const footer = paging && paging.total > 0 && (
    <Group justify="space-between" px="md" py="sm" className={classes.footer}>
      <Text size="sm" c="dimmed" style={{ fontVariantNumeric: 'tabular-nums' }}>
        {t('common.rangeOf', { from, to, total: paging.total })}
      </Text>
      {paging.total > paging.pageSize && (
        <Pagination size="sm" value={paging.page} onChange={paging.onChange} total={Math.ceil(paging.total / paging.pageSize)} />
      )}
    </Group>
  );

  const header = (
    <Group justify="space-between" px="md" pt="sm" pb={toolbar ? 'sm' : 0} gap="sm">
      <Group gap="sm">{toolbar}</Group>
      <Tooltip label={density === 'compact' ? t('common.comfortable') : t('common.compact')}>
        <ActionIcon
          variant="subtle"
          color="gray"
          aria-label={density === 'compact' ? t('common.comfortable') : t('common.compact')}
          onClick={() => setDensity(density === 'compact' ? 'comfortable' : 'compact')}
        >
          {density === 'compact' ? <IconBaselineDensityLarge size={18} /> : <IconBaselineDensityMedium size={18} />}
        </ActionIcon>
      </Tooltip>
    </Group>
  );

  if (bare) {
    return (
      <>
        {table}
        {footer}
      </>
    );
  }
  return (
    <Card padding={0} style={{ overflow: 'visible' }}>
      {header}
      {table}
      {footer}
    </Card>
  );
}
