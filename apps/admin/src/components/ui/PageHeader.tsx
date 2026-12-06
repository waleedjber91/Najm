import { ActionIcon, Anchor, Breadcrumbs, Group, Menu, Stack, Text, Title } from '@mantine/core';
import { IconDots } from '@tabler/icons-react';
import type { ReactNode } from 'react';
import { useTranslation } from 'react-i18next';
import { Link } from 'react-router';

export interface Crumb {
  label: string;
  to?: string;
}

export interface MenuAction {
  label: string;
  icon?: ReactNode;
  onClick: () => void;
  color?: string;
  disabled?: boolean;
}

/**
 * Page title with an optional subtitle and breadcrumbs, the primary actions (`children`) and secondary
 * actions in a "more" menu.
 */
export function PageHeader({
  title,
  subtitle,
  breadcrumbs,
  menu,
  badge,
  children,
}: {
  title: ReactNode;
  subtitle?: ReactNode;
  breadcrumbs?: Crumb[];
  menu?: MenuAction[];
  /** Shown next to the title (e.g. a status badge). */
  badge?: ReactNode;
  children?: ReactNode;
}) {
  const { t } = useTranslation();
  return (
    <Stack gap={6} mb="lg">
      {breadcrumbs && breadcrumbs.length > 0 && (
        <Breadcrumbs separator="›" separatorMargin={6} styles={{ separator: { color: 'var(--mantine-color-dimmed)' } }}>
          {breadcrumbs.map((c) =>
            c.to ? (
              <Anchor key={c.label} component={Link} to={c.to} size="sm" c="dimmed">
                {c.label}
              </Anchor>
            ) : (
              <Text key={c.label} size="sm" c="dimmed">
                {c.label}
              </Text>
            ),
          )}
        </Breadcrumbs>
      )}
      <Group justify="space-between" align="flex-end" gap="md" wrap="wrap">
        <Stack gap={2} style={{ minWidth: 0 }}>
          <Group gap="sm" wrap="wrap">
            <Title order={2}>{title}</Title>
            {badge}
          </Group>
          {subtitle && (
            <Text c="dimmed" size="sm">
              {subtitle}
            </Text>
          )}
        </Stack>
        {(children || (menu && menu.length > 0)) && (
          <Group gap="xs" wrap="wrap">
            {children}
            {menu && menu.length > 0 && (
              <Menu position="bottom-end">
                <Menu.Target>
                  <ActionIcon variant="default" size="lg" aria-label={t('common.more')}>
                    <IconDots size={18} />
                  </ActionIcon>
                </Menu.Target>
                <Menu.Dropdown>
                  {menu.map((item) => (
                    <Menu.Item
                      key={item.label}
                      leftSection={item.icon}
                      color={item.color}
                      disabled={item.disabled}
                      onClick={item.onClick}
                    >
                      {item.label}
                    </Menu.Item>
                  ))}
                </Menu.Dropdown>
              </Menu>
            )}
          </Group>
        )}
      </Group>
    </Stack>
  );
}
