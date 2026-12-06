import { Badge, Group, NumberInput, Stack, Switch, Table, Text } from '@mantine/core';
import { useQuery } from '@tanstack/react-query';
import { useTranslation } from 'react-i18next';
import { api } from '../api/client';
import type { Lookup, Price } from '../api/types';
import { useLocalName } from '../lib/format';

/**
 * Price (JOD, 3 decimals) and duration per vehicle category, as a matrix with every category: switch a category
 * on to offer the service for it. Categories left off are not in the list (the service is not bookable for them).
 */
export function PricesEditor({ value, onChange }: { value: Price[]; onChange: (prices: Price[]) => void }) {
  const { t } = useTranslation();
  const localName = useLocalName();
  const categories = useQuery({
    queryKey: ['/admin/vehicle-categories'],
    queryFn: () => api.get<Lookup[]>('/admin/vehicle-categories'),
  });

  const byCategory = new Map(value.map((p) => [p.vehicleCategoryId, p]));
  const update = (categoryId: string, patch: Partial<Price>) =>
    onChange(value.map((p) => (p.vehicleCategoryId === categoryId ? { ...p, ...patch } : p)));
  const toggle = (categoryId: string, on: boolean) =>
    onChange(
      on
        ? [...value, { vehicleCategoryId: categoryId, price: 0, durationMinutes: 45 }]
        : value.filter((p) => p.vehicleCategoryId !== categoryId),
    );

  return (
    <Stack gap="xs">
      <Group justify="space-between">
        <Text fw={600} size="sm">
          {t('catalog.prices')}
        </Text>
        {value.length === 0 ? (
          <Badge color="orange">{t('catalog.noPrices')}</Badge>
        ) : (
          <Text size="xs" c="dimmed">
            {t('catalog.priceSummary', { count: value.length })}
          </Text>
        )}
      </Group>
      <Table withTableBorder verticalSpacing={6} highlightOnHover={false}>
        <Table.Thead>
          <Table.Tr>
            <Table.Th>{t('catalog.vehicleCategory')}</Table.Th>
            <Table.Th w={160}>{t('catalog.price')}</Table.Th>
            <Table.Th w={140}>{t('catalog.duration')}</Table.Th>
          </Table.Tr>
        </Table.Thead>
        <Table.Tbody>
          {(categories.data ?? []).map((c) => {
            const price = byCategory.get(c.id);
            return (
              <Table.Tr key={c.id} style={price ? undefined : { backgroundColor: 'var(--app-surface-muted)' }}>
                <Table.Td>
                  <Switch
                    checked={!!price}
                    onChange={(e) => toggle(c.id, e.currentTarget.checked)}
                    label={
                      <Text size="sm" fw={price ? 500 : 400} c={price ? undefined : 'dimmed'}>
                        {localName(c)}
                        {!c.isActive && (
                          <Text span size="xs" c="dimmed">
                            {' '}
                            ({t('common.inactive')})
                          </Text>
                        )}
                      </Text>
                    }
                  />
                </Table.Td>
                <Table.Td>
                  {price ? (
                    <NumberInput
                      aria-label={`${t('catalog.price')} · ${localName(c)}`}
                      value={price.price}
                      onChange={(v) => update(c.id, { price: Number(v) || 0 })}
                      min={0}
                      decimalScale={3}
                      fixedDecimalScale
                      step={0.5}
                      rightSection={
                        <Text size="xs" c="dimmed">
                          {t('common.jod')}
                        </Text>
                      }
                      rightSectionWidth={44}
                    />
                  ) : (
                    <Text size="sm" c="dimmed">
                      —
                    </Text>
                  )}
                </Table.Td>
                <Table.Td>
                  {price ? (
                    <NumberInput
                      aria-label={`${t('catalog.duration')} · ${localName(c)}`}
                      value={price.durationMinutes}
                      onChange={(v) => update(c.id, { durationMinutes: Number(v) || 0 })}
                      min={5}
                      step={5}
                      allowDecimal={false}
                      rightSection={
                        <Text size="xs" c="dimmed">
                          {t('common.minutes')}
                        </Text>
                      }
                      rightSectionWidth={44}
                    />
                  ) : (
                    <Text size="sm" c="dimmed">
                      —
                    </Text>
                  )}
                </Table.Td>
              </Table.Tr>
            );
          })}
        </Table.Tbody>
      </Table>
    </Stack>
  );
}

/** "7.500 – 12.000 JOD" style summary for tables. */
export function PriceRange({ prices }: { prices: Price[] }) {
  const { t } = useTranslation();
  if (prices.length === 0) {
    return (
      <Text size="sm" c="orange">
        —
      </Text>
    );
  }
  const values = prices.map((p) => p.price);
  const min = Math.min(...values).toFixed(3);
  const max = Math.max(...values).toFixed(3);
  return (
    <Text size="sm">
      {min === max ? min : `${min} – ${max}`} {t('common.jod')}{' '}
      <Text span c="dimmed" size="xs">
        ({t('catalog.priceSummary', { count: prices.length })})
      </Text>
    </Text>
  );
}

/** Each vehicle category's price and duration as small chips (catalogue cards). */
export function PriceChips({ prices }: { prices: Price[] }) {
  const { t } = useTranslation();
  const localName = useLocalName();
  const categories = useQuery({
    queryKey: ['/admin/vehicle-categories'],
    queryFn: () => api.get<Lookup[]>('/admin/vehicle-categories'),
  });
  if (prices.length === 0) {
    return <Badge color="orange">{t('catalog.noPrices')}</Badge>;
  }
  return (
    <Stack gap={4}>
      {prices.map((p) => (
        <Group key={p.vehicleCategoryId} justify="space-between" wrap="nowrap" gap="xs">
          <Text size="xs" c="dimmed" truncate>
            {localName(categories.data?.find((c) => c.id === p.vehicleCategoryId))}
          </Text>
          <Text size="xs" fw={600} className="tabular" style={{ whiteSpace: 'nowrap' }}>
            {p.price.toFixed(3)} {t('common.jod')} · {p.durationMinutes} {t('common.minutes')}
          </Text>
        </Group>
      ))}
    </Stack>
  );
}
