import { Button, Card, CloseButton, Group, Pill, Stack, TextInput } from '@mantine/core';
import { IconSearch } from '@tabler/icons-react';
import type { ReactNode } from 'react';
import { useTranslation } from 'react-i18next';

export interface ActiveFilter {
  key: string;
  label: ReactNode;
  onRemove: () => void;
}

/**
 * Search, filter controls and a row of active-filter chips with "Clear all". Purely visual: the page keeps
 * owning its filters (in the URL), and passes the handlers in.
 */
export function FilterBar({
  search,
  presets,
  children,
  active = [],
  onClearAll,
  end,
}: {
  search?: { value: string; onChange: (value: string) => void; placeholder?: string; onSubmit?: () => void };
  /** Quick presets shown before the controls (e.g. a SegmentedControl). */
  presets?: ReactNode;
  /** The filter controls (selects, date range…). */
  children?: ReactNode;
  active?: ActiveFilter[];
  onClearAll?: () => void;
  /** Shown at the end of the bar (e.g. a CSV download). */
  end?: ReactNode;
}) {
  const { t } = useTranslation();
  return (
    <Card padding="sm" mb="md">
      <Stack gap="sm">
        {presets}
        <Group gap="sm" align="flex-end" wrap="wrap">
          {search && (
            <TextInput
              aria-label={t('common.search')}
              placeholder={search.placeholder ?? t('common.search')}
              leftSection={<IconSearch size={16} />}
              value={search.value}
              onChange={(e) => search.onChange(e.currentTarget.value)}
              onKeyDown={(e) => {
                if (e.key === 'Enter') search.onSubmit?.();
              }}
              rightSection={search.value ? <CloseButton size="sm" aria-label={t('common.clear')} onClick={() => search.onChange('')} /> : null}
              style={{ flex: '1 1 240px', maxWidth: 360 }}
            />
          )}
          {children}
          {end && (
            <Group gap="xs" ms="auto">
              {end}
            </Group>
          )}
        </Group>
        {active.length > 0 && (
          <Group gap={6}>
            {active.map((f) => (
              <Pill key={f.key} withRemoveButton onRemove={f.onRemove} removeButtonProps={{ 'aria-label': t('common.remove') }}>
                {f.label}
              </Pill>
            ))}
            {onClearAll && (
              <Button variant="subtle" size="compact-xs" onClick={onClearAll}>
                {t('common.clearAll')}
              </Button>
            )}
          </Group>
        )}
      </Stack>
    </Card>
  );
}
