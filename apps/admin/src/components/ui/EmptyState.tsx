import { Button, Stack, Text, ThemeIcon } from '@mantine/core';
import { IconInbox } from '@tabler/icons-react';
import type { ReactNode } from 'react';

/** Friendly "nothing here" with an optional hint and action. */
export function EmptyState({
  icon,
  title,
  hint,
  action,
  compact = false,
}: {
  icon?: ReactNode;
  title: string;
  hint?: ReactNode;
  action?: { label: string; onClick: () => void; icon?: ReactNode };
  compact?: boolean;
}) {
  return (
    <Stack align="center" gap={compact ? 6 : 10} py={compact ? 'lg' : 48} px="md" ta="center">
      <ThemeIcon size={compact ? 40 : 56} radius="xl" variant="light" color="gray">
        {icon ?? <IconInbox size={compact ? 20 : 28} />}
      </ThemeIcon>
      <Text fw={600}>{title}</Text>
      {hint && (
        <Text size="sm" c="dimmed" maw={420}>
          {hint}
        </Text>
      )}
      {action && (
        <Button mt={4} variant="light" leftSection={action.icon} onClick={action.onClick}>
          {action.label}
        </Button>
      )}
    </Stack>
  );
}
