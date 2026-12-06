import {
  ActionIcon,
  AppShell,
  Avatar,
  Badge,
  Box,
  Breadcrumbs,
  Burger,
  Button,
  Divider,
  Group,
  Menu,
  NavLink,
  ScrollArea,
  Stack,
  Text,
  Tooltip,
  UnstyledButton,
  useComputedColorScheme,
  useMantineColorScheme,
} from '@mantine/core';
import { useDisclosure, useLocalStorage } from '@mantine/hooks';
import { Spotlight, spotlight, type SpotlightActionData } from '@mantine/spotlight';
import {
  IconCalendarSearch,
  IconLayoutSidebarLeftCollapse,
  IconLayoutSidebarLeftExpand,
  IconLogout,
  IconMoon,
  IconPlus,
  IconSearch,
  IconSun,
  IconLanguage,
  IconUserShield,
} from '@tabler/icons-react';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Link, Outlet, NavLink as RouterLink, useLocation, useNavigate } from 'react-router';
import { signOut, useSession } from '../auth/auth';
import { ErrorBoundary } from '../components/errors';
import { changeLanguage, currentLanguage } from '../i18n';
import { logoOf, useBranding } from '../lib/branding';
import { businessToday } from '../lib/format';
import { missingAttendance, useAttendanceToday, useNeedsAttention } from '../lib/live';
import classes from './AdminLayout.module.css';
import { findNav, isActivePath, useNavSections, type NavItem, type NavSection } from './nav';

export function LanguageToggle() {
  const { t } = useTranslation();
  return (
    <Button
      variant="subtle"
      color="gray"
      size="compact-sm"
      leftSection={<IconLanguage size={16} />}
      onClick={() => changeLanguage(currentLanguage() === 'ar' ? 'en' : 'ar')}
    >
      {t('app.language')}
    </Button>
  );
}

export function ColorSchemeToggle() {
  const { t } = useTranslation();
  const { setColorScheme } = useMantineColorScheme();
  const scheme = useComputedColorScheme('light');
  const label = scheme === 'dark' ? t('app.lightMode') : t('app.darkMode');
  return (
    <Tooltip label={label}>
      <ActionIcon variant="subtle" color="gray" size="lg" aria-label={label} onClick={() => setColorScheme(scheme === 'dark' ? 'light' : 'dark')}>
        {scheme === 'dark' ? <IconSun size={18} /> : <IconMoon size={18} />}
      </ActionIcon>
    </Tooltip>
  );
}

/** Live counts for the sidebar badges (same queries as the dashboard). */
function useBadges(): Record<NonNullable<NavItem['badge']>, number> {
  const today = businessToday();
  const attention = useNeedsAttention(today);
  const attendance = useAttendanceToday(today);
  return {
    attention: attention.data?.total ?? 0,
    attendance: missingAttendance(attendance.data, attendance.dataUpdatedAt),
  };
}

function CountBadge({ count, color }: { count: number; color: string }) {
  if (count <= 0) return null;
  return (
    <Badge size="sm" variant="filled" color={color} circle={count < 10} style={{ fontVariantNumeric: 'tabular-nums' }}>
      {count > 99 ? '99+' : count}
    </Badge>
  );
}

const badgeColor = { attention: 'orange', attendance: 'yellow' } as const;

function SidebarFull({ sections, onNavigate }: { sections: NavSection[]; onNavigate: () => void }) {
  const { pathname } = useLocation();
  const badges = useBadges();
  const current = findNav(sections, pathname)?.section.key;
  // Groups the user opened or closed; the current page's group starts open.
  const [toggled, setToggled] = useState<Record<string, boolean>>({});
  const isOpen = (key: string) => toggled[key] ?? (key === current || key === 'operations');

  return (
    <Stack gap={2}>
      {sections.map((section) => (
        <NavLink
          key={section.key}
          label={section.title}
          classNames={{ label: classes.groupLabel }}
          opened={isOpen(section.key)}
          onChange={(opened) => setToggled((t) => ({ ...t, [section.key]: opened }))}
          childrenOffset={0}
          py={6}
        >
          {section.items.map((item) => (
            <NavLink
              key={item.to}
              component={RouterLink}
              to={item.to}
              label={item.label}
              leftSection={<item.icon size={18} stroke={1.7} />}
              rightSection={item.badge ? <CountBadge count={badges[item.badge]} color={badgeColor[item.badge]} /> : null}
              active={isActivePath(pathname, item.to)}
              className={classes.item}
              onClick={onNavigate}
            />
          ))}
        </NavLink>
      ))}
    </Stack>
  );
}

function SidebarIcons({ sections, dir }: { sections: NavSection[]; dir: 'rtl' | 'ltr' }) {
  const { pathname } = useLocation();
  const badges = useBadges();
  return (
    <Stack gap={4} align="center">
      {sections.map((section, i) => (
        <Stack key={section.key} gap={4} align="center">
          {i > 0 && <Divider w={32} my={4} />}
          {section.items.map((item) => {
            const count = item.badge ? badges[item.badge] : 0;
            return (
              <Tooltip key={item.to} label={item.label} position={dir === 'rtl' ? 'left' : 'right'}>
                <UnstyledButton
                  component={RouterLink}
                  to={item.to}
                  className={classes.iconItem}
                  data-active={isActivePath(pathname, item.to) || undefined}
                  aria-label={item.label}
                >
                  <item.icon size={20} stroke={1.7} />
                  {count > 0 && (
                    <Box
                      pos="absolute"
                      top={6}
                      style={{ insetInlineEnd: 8, width: 8, height: 8, borderRadius: 8 }}
                      bg={`var(--mantine-color-${badgeColor[item.badge!]}-filled)`}
                    />
                  )}
                </UnstyledButton>
              </Tooltip>
            );
          })}
        </Stack>
      ))}
    </Stack>
  );
}

/** ⌘K / Ctrl+K: jump to any page, or find a booking by reference, plate or mobile (the Bookings search). */
function CommandPalette({ sections }: { sections: NavSection[] }) {
  const { t } = useTranslation();
  const navigate = useNavigate();
  const [text, setText] = useState('');
  const trimmed = text.trim();
  const actions: SpotlightActionData[] = [
    ...(trimmed
      ? [
          {
            id: 'find-booking',
            label: t('app.findBooking', { query: trimmed }),
            description: t('app.findBookingHint'),
            leftSection: <IconCalendarSearch size={20} />,
            onClick: () => navigate(`/bookings?search=${encodeURIComponent(trimmed)}`),
          },
        ]
      : []),
    ...sections.flatMap((section) =>
      section.items.map((item) => ({
        id: item.to,
        label: item.label,
        description: section.title,
        leftSection: <item.icon size={20} stroke={1.6} />,
        onClick: () => navigate(item.to),
      })),
    ),
    {
      id: 'new-booking',
      label: t('bookings.new'),
      description: t('nav.bookings'),
      leftSection: <IconPlus size={20} />,
      onClick: () => navigate('/bookings/new'),
    },
  ];
  return (
    <Spotlight
      actions={actions}
      query={text}
      onQueryChange={setText}
      shortcut={['mod + K']}
      nothingFound={t('app.nothingFound')}
      highlightQuery
      limit={12}
      scrollable
      maxHeight={420}
      radius="lg"
      searchProps={{ leftSection: <IconSearch size={18} />, placeholder: t('app.searchPlaceholder') }}
      filter={(query, items) => {
        const q = query.trim().toLowerCase();
        if (!q) return items;
        // "Find booking" always stays first; pages match on their name or group.
        return items.filter((item) => {
          if (!('id' in item)) return false;
          if (item.id === 'find-booking') return true;
          return `${item.label} ${item.description ?? ''}`.toLowerCase().includes(q);
        });
      }}
    />
  );
}

function PageCrumbs({ sections }: { sections: NavSection[] }) {
  const { t } = useTranslation();
  const { pathname } = useLocation();
  const match = findNav(sections, pathname);
  if (!match) return null;
  const isDetail = pathname !== match.item.to && match.item.to !== '/';
  const isNew = pathname.endsWith('/new');
  const crumbs = [
    <Text key="section" size="sm" c="dimmed">
      {match.section.title}
    </Text>,
    isDetail ? (
      <Text key="item" size="sm" c="dimmed" component={Link} to={match.item.to} td="none">
        {match.item.label}
      </Text>
    ) : (
      <Text key="item" size="sm" fw={600}>
        {match.item.label}
      </Text>
    ),
  ];
  if (isDetail) {
    crumbs.push(
      <Text key="detail" size="sm" fw={600}>
        {isNew ? t('app.new') : t('app.details')}
      </Text>,
    );
  }
  return (
    <Breadcrumbs separator="›" separatorMargin={6} visibleFrom="md">
      {crumbs}
    </Breadcrumbs>
  );
}

export function AdminLayout() {
  const { t, i18n } = useTranslation();
  const branding = useBranding();
  const [opened, { toggle, close }] = useDisclosure();
  const [collapsed, setCollapsed] = useLocalStorage({ key: 'admin.navCollapsed', defaultValue: false });
  const session = useSession();
  const location = useLocation();
  const sections = useNavSections();
  const dir = i18n.language === 'ar' ? 'rtl' : 'ltr';
  const appName = branding.appName[i18n.language === 'ar' ? 'ar' : 'en'];
  const mobile = session?.user.mobile ?? '';
  const mac = typeof navigator !== 'undefined' && /Mac|iPhone|iPad/.test(navigator.platform);

  const brandBlock = (
    <Group gap="sm" wrap="nowrap" px={collapsed ? 0 : 'md'} justify={collapsed ? 'center' : 'flex-start'} className={classes.brand}>
      <Box
        component="img"
        src={logoOf(branding)}
        alt=""
        w={32}
        h={32}
        style={{ objectFit: 'contain', borderRadius: 8, background: 'white' }}
      />
      {!collapsed && (
        <Stack gap={0} style={{ minWidth: 0 }}>
          <Text fw={700} lh={1.2} truncate>
            {appName}
          </Text>
          <Text size="xs" c="dimmed" lh={1.2}>
            {t('app.admin')}
          </Text>
        </Stack>
      )}
    </Group>
  );

  return (
    <AppShell
      header={{ height: 60 }}
      navbar={{ width: collapsed ? 76 : 264, breakpoint: 'sm', collapsed: { mobile: !opened } }}
      padding={0}
    >
      <AppShell.Header className={classes.header}>
        <Group h="100%" px="md" justify="space-between" wrap="nowrap" gap="sm">
          <Group gap="sm" wrap="nowrap">
            <Burger opened={opened} onClick={toggle} hiddenFrom="sm" size="sm" aria-label={t('app.menu')} />
            <Box hiddenFrom="sm">
              <Box component="img" src={logoOf(branding)} alt={appName} w={28} h={28} style={{ objectFit: 'contain' }} />
            </Box>
            <PageCrumbs sections={sections} />
          </Group>
          <Group gap={6} wrap="nowrap">
            <UnstyledButton className={classes.searchButton} onClick={spotlight.open} visibleFrom="md" aria-label={t('app.search')}>
              <Group gap={8} wrap="nowrap" justify="space-between">
                <Group gap={8} wrap="nowrap">
                  <IconSearch size={16} />
                  <Text size="sm">{t('app.search')}</Text>
                </Group>
                <Text component="kbd" className={classes.kbd} dir="ltr">
                  {mac ? '⌘K' : 'Ctrl K'}
                </Text>
              </Group>
            </UnstyledButton>
            <ActionIcon variant="subtle" color="gray" size="lg" hiddenFrom="md" onClick={spotlight.open} aria-label={t('app.search')}>
              <IconSearch size={18} />
            </ActionIcon>
            {/* The Bookings pages have their own "New booking" button. */}
            {!location.pathname.startsWith('/bookings') && (
              <Button component={Link} to="/bookings/new" leftSection={<IconPlus size={16} />} size="sm" visibleFrom="sm">
                {t('bookings.new')}
              </Button>
            )}
            <ColorSchemeToggle />
            <LanguageToggle />
            <Menu position="bottom-end" width={220}>
              <Menu.Target>
                <UnstyledButton aria-label={t('app.account')}>
                  <Avatar radius="xl" size={32} color="brand" variant="filled">
                    <IconUserShield size={18} />
                  </Avatar>
                </UnstyledButton>
              </Menu.Target>
              <Menu.Dropdown>
                <Menu.Label>{t('app.signedInAs')}</Menu.Label>
                <Text px="sm" pb="xs" size="sm" fw={600} dir="ltr" ta="start">
                  {mobile}
                </Text>
                <Menu.Divider />
                <Menu.Item color="red" leftSection={<IconLogout size={16} />} onClick={() => void signOut()}>
                  {t('app.signOut')}
                </Menu.Item>
              </Menu.Dropdown>
            </Menu>
          </Group>
        </Group>
      </AppShell.Header>

      <AppShell.Navbar className={classes.navbar} aria-label={t('app.menu')}>
        <AppShell.Section visibleFrom="sm">{brandBlock}</AppShell.Section>
        <AppShell.Section grow component={ScrollArea} p={collapsed ? 'xs' : 'sm'}>
          {collapsed ? <SidebarIcons sections={sections} dir={dir} /> : <SidebarFull sections={sections} onNavigate={close} />}
        </AppShell.Section>
        <AppShell.Section p="xs" visibleFrom="sm" style={{ borderTop: '1px solid var(--app-border)' }}>
          <Tooltip label={collapsed ? t('app.expandMenu') : t('app.collapseMenu')} position={dir === 'rtl' ? 'left' : 'right'}>
            <ActionIcon
              variant="subtle"
              color="gray"
              size="lg"
              mx={collapsed ? 'auto' : undefined}
              display="flex"
              onClick={() => setCollapsed(!collapsed)}
              aria-label={collapsed ? t('app.expandMenu') : t('app.collapseMenu')}
              style={{ transform: dir === 'rtl' ? 'scaleX(-1)' : undefined }}
            >
              {collapsed ? <IconLayoutSidebarLeftExpand size={18} /> : <IconLayoutSidebarLeftCollapse size={18} />}
            </ActionIcon>
          </Tooltip>
        </AppShell.Section>
      </AppShell.Navbar>

      <AppShell.Main className={classes.main}>
        <Box className={classes.page} p={{ base: 'md', md: 'lg' }}>
          <ErrorBoundary key={location.pathname}>
            <Outlet />
          </ErrorBoundary>
        </Box>
      </AppShell.Main>
      <CommandPalette sections={sections} />
    </AppShell>
  );
}
