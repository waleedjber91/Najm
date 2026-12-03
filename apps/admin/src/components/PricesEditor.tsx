import { ActionIcon, Button, Group, NumberInput, Select, Stack, Text } from '@mantine/core';
import { IconPlus, IconTrash } from '@tabler/icons-react';
import { useQuery } from '@tanstack/react-query';
import { useTranslation } from 'react-i18next';
import { api } from '../api/client';
import type { Lookup, Price } from '../api/types';
import { useLocalName } from '../lib/format';

/** One row per vehicle category: price (JOD, 3 decimals) and duration. */
export function PricesEditor({ value, onChange }: { value: Price[]; onChange: (prices: Price[]) => void }) {
  const { t } = useTranslation();
  const localName = useLocalName();
  const categories = useQuery({
    queryKey: ['/admin/vehicle-categories'],
    queryFn: () => api.get<Lookup[]>('/admin/vehicle-categories'),
  });

  const used = new Set(value.map((p) => p.vehicleCategoryId));
  const unused = (categories.data ?? []).filter((c) => !used.has(c.id));
  const update = (index: number, patch: Partial<Price>) =>
    onChange(value.map((p, i) => (i === index ? { ...p, ...patch } : p)));

  return (
    <Stack gap="xs">
      <Text fw={500} size="sm">
        {t('catalog.prices')}
      </Text>
      {value.length === 0 && (
        <Text size="sm" c="orange">
          {t('catalog.noPrices')}
        </Text>
      )}
      {value.map((price, index) => (
        <Group key={price.vehicleCategoryId || index} align="flex-end" wrap="nowrap">
          <Select
            label={index === 0 ? t('catalog.vehicleCategory') : undefined}
            data={(categories.data ?? [])
              .filter((c) => c.id === price.vehicleCategoryId || !used.has(c.id))
              .map((c) => ({ value: c.id, label: localName(c) }))}
            value={price.vehicleCategoryId || null}
            onChange={(id) => update(index, { vehicleCategoryId: id ?? '' })}
            style={{ flex: 2 }}
          />
          <NumberInput
            label={index === 0 ? t('catalog.price') : undefined}
            value={price.price}
            onChange={(v) => update(index, { price: Number(v) || 0 })}
            min={0}
            decimalScale={3}
            fixedDecimalScale
            step={0.5}
            style={{ flex: 1 }}
          />
          <NumberInput
            label={index === 0 ? t('catalog.duration') : undefined}
            value={price.durationMinutes}
            onChange={(v) => update(index, { durationMinutes: Number(v) || 0 })}
            min={5}
            step={5}
            allowDecimal={false}
            style={{ flex: 1 }}
          />
          <ActionIcon
            variant="subtle"
            color="red"
            mb={6}
            aria-label={t('common.remove')}
            onClick={() => onChange(value.filter((_, i) => i !== index))}
          >
            <IconTrash size={16} />
          </ActionIcon>
        </Group>
      ))}
      <Group>
        <Button
          variant="light"
          size="xs"
          leftSection={<IconPlus size={14} />}
          disabled={unused.length === 0}
          onClick={() => onChange([...value, { vehicleCategoryId: unused[0]?.id ?? '', price: 0, durationMinutes: 45 }])}
        >
          {t('catalog.addPrice')}
        </Button>
      </Group>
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
