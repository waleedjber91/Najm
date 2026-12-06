import { Anchor, Avatar, Group, Stack, Text } from '@mantine/core';
import type { ReactNode } from 'react';
import { Link } from 'react-router';
import { initialOf } from '../../lib/format';

/** A customer, employee or booking: avatar initial, name and an optional second line, linking to its page. */
export function EntityLink({
  to,
  name,
  sub,
  color = 'brand',
  avatar = true,
}: {
  to?: string;
  name: string;
  sub?: ReactNode;
  color?: string;
  avatar?: boolean;
}) {
  const label = to ? (
    <Anchor component={Link} to={to} size="sm" fw={500} lineClamp={1}>
      {name}
    </Anchor>
  ) : (
    <Text size="sm" fw={500} lineClamp={1}>
      {name}
    </Text>
  );
  return (
    <Group gap="sm" wrap="nowrap">
      {avatar && (
        <Avatar size={30} radius="xl" color={color} variant="light">
          {initialOf(name)}
        </Avatar>
      )}
      <Stack gap={0} style={{ minWidth: 0 }}>
        {label}
        {sub && (
          <Text size="xs" c="dimmed" dir="ltr" ta="start" lineClamp={1}>
            {sub}
          </Text>
        )}
      </Stack>
    </Group>
  );
}
