import { Card, Group, SimpleGrid, Stack, Text, ThemeIcon, Title, type CardProps } from '@mantine/core';
import type { ReactNode } from 'react';

/** A card with a title row (optional icon and actions). */
export function SectionCard({
  title,
  icon,
  actions,
  description,
  children,
  ...props
}: {
  title: ReactNode;
  icon?: ReactNode;
  actions?: ReactNode;
  description?: ReactNode;
  children: ReactNode;
} & Omit<CardProps, 'title' | 'children'>) {
  return (
    <Card {...props}>
      <Group justify="space-between" mb="md" gap="sm" wrap="nowrap" align="flex-start">
        <Group gap="sm" wrap="nowrap">
          {icon && (
            <ThemeIcon variant="light" radius="md" size={32}>
              {icon}
            </ThemeIcon>
          )}
          <Stack gap={0}>
            <Title order={4}>{title}</Title>
            {description && (
              <Text size="sm" c="dimmed">
                {description}
              </Text>
            )}
          </Stack>
        </Group>
        {actions && <Group gap="xs">{actions}</Group>}
      </Group>
      {children}
    </Card>
  );
}

export interface KeyValueItem {
  label: ReactNode;
  value: ReactNode;
  /** Take the whole row. */
  wide?: boolean;
}

/** Label / value pairs for detail pages. Empty values show a dash. */
export function KeyValue({ items, cols = 2 }: { items: KeyValueItem[]; cols?: number }) {
  return (
    <SimpleGrid cols={{ base: 1, sm: cols }} spacing="md" verticalSpacing="sm">
      {items.map((item, i) => (
        <Stack key={i} gap={2} style={item.wide ? { gridColumn: '1 / -1' } : undefined}>
          <Text size="xs" c="dimmed" fw={500}>
            {item.label}
          </Text>
          <Text size="sm" component="div" style={{ fontVariantNumeric: 'tabular-nums' }}>
            {item.value === null || item.value === undefined || item.value === '' ? '—' : item.value}
          </Text>
        </Stack>
      ))}
    </SimpleGrid>
  );
}
