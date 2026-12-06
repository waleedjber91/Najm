import { Card, Group, Stack, Text, ThemeIcon, UnstyledButton } from '@mantine/core';
import { Sparkline } from '@mantine/charts';
import { IconArrowDownRight, IconArrowUpRight, IconMinus } from '@tabler/icons-react';
import type { ReactNode } from 'react';
import { useTranslation } from 'react-i18next';
import { Link } from 'react-router';

export interface Delta {
  /** Today minus the comparison value (e.g. yesterday). */
  value: number;
  /** For counts such as "needs attention", going up is bad. */
  upIsGood?: boolean;
  /** Formats the change (default: the number with a sign). */
  format?: (value: number) => string;
  /** Default "vs yesterday". */
  label?: string;
}

/** A KPI: label, big number, optional change, optional mini trend and a link to the related page. */
export function StatCard({
  label,
  value,
  icon,
  color = 'brand',
  delta,
  sparkline,
  hint,
  to,
}: {
  label: string;
  value: ReactNode;
  icon?: ReactNode;
  color?: string;
  delta?: Delta;
  sparkline?: number[];
  hint?: ReactNode;
  to?: string;
}) {
  const { t } = useTranslation();
  const body = (
    <Stack gap={8} h="100%">
      <Group justify="space-between" align="flex-start" wrap="nowrap">
        <Text size="sm" c="dimmed" fw={500}>
          {label}
        </Text>
        {icon && (
          <ThemeIcon size={36} radius="md" variant="light" color={color}>
            {icon}
          </ThemeIcon>
        )}
      </Group>
      <Text component="div" fz={30} fw={700} lh={1.1} style={{ fontVariantNumeric: 'tabular-nums' }}>
        {value}
      </Text>
      {(delta || hint) && (
        <Group gap={6} wrap="nowrap">
          {delta && <DeltaText delta={delta} />}
          {delta && (
            <Text size="xs" c="dimmed">
              {delta.label ?? t('common.vsYesterday')}
            </Text>
          )}
          {!delta && hint && (
            <Text size="xs" c="dimmed">
              {hint}
            </Text>
          )}
        </Group>
      )}
      {sparkline && sparkline.length > 1 && (
        <Sparkline mt="auto" h={36} data={sparkline} curveType="monotone" color={color} fillOpacity={0.2} strokeWidth={2} />
      )}
    </Stack>
  );
  return (
    <Card h="100%" padding="md">
      {to ? (
        <UnstyledButton component={Link} to={to} h="100%" style={{ display: 'block' }}>
          {body}
        </UnstyledButton>
      ) : (
        body
      )}
    </Card>
  );
}

function DeltaText({ delta }: { delta: Delta }) {
  const { value, upIsGood = true, format } = delta;
  const color = value === 0 ? 'dimmed' : value > 0 === upIsGood ? 'green' : 'red';
  const Icon = value === 0 ? IconMinus : value > 0 ? IconArrowUpRight : IconArrowDownRight;
  const text = format ? format(value) : `${value > 0 ? '+' : ''}${value}`;
  return (
    <Group gap={2} wrap="nowrap" c={color}>
      <Icon size={14} stroke={2.2} aria-hidden />
      <Text size="xs" fw={600} c={color} dir="ltr" style={{ fontVariantNumeric: 'tabular-nums' }}>
        {text}
      </Text>
    </Group>
  );
}
