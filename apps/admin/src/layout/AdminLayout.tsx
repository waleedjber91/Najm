import { AppShell, Burger, Button, Group, NavLink, ScrollArea, Text, Title } from '@mantine/core';
import { useDisclosure } from '@mantine/hooks';
import {
  IconBrush,
  IconCalendarCog,
  IconClipboardCheck,
  IconHistory,
  IconReportAnalytics,
  IconCalendarEvent,
  IconCalendarSearch,
  IconCar,
  IconCash,
  IconBell,
  IconCategory,
  IconDiscount,
  IconHeadset,
  IconStar,
  IconLayoutDashboard,
  IconLogout,
  IconMap2,
  IconPackage,
  IconPalette,
  IconPlus,
  IconTag,
  IconUserCircle,
  IconUsers,
} from '@tabler/icons-react';
import type { ReactNode } from 'react';
import { useTranslation } from 'react-i18next';
import { Outlet, NavLink as RouterLink, useLocation } from 'react-router';
import { signOut, useSession } from '../auth/auth';
import { ErrorBoundary } from '../components/errors';
import { logoOf, useBranding } from '../lib/branding';
import { changeLanguage, currentLanguage } from '../i18n';

interface Item {
  to: string;
  label: string;
  icon: ReactNode;
}

export function LanguageToggle() {
  const { t } = useTranslation();
  return (
    <Button variant="subtle" size="compact-sm" onClick={() => changeLanguage(currentLanguage() === 'ar' ? 'en' : 'ar')}>
      {t('app.language')}
    </Button>
  );
}

export function AdminLayout() {
  const { t, i18n } = useTranslation();
  const branding = useBranding();
  const [opened, { toggle, close }] = useDisclosure();
  const session = useSession();
  const location = useLocation();

  const sections: { title: string; items: Item[] }[] = [
    {
      title: t('nav.operations'),
      items: [
        { to: '/', label: t('nav.dashboard'), icon: <IconLayoutDashboard size={18} /> },
        { to: '/bookings', label: t('nav.bookings'), icon: <IconCalendarEvent size={18} /> },
        { to: '/customers', label: t('nav.customers'), icon: <IconUserCircle size={18} /> },
        { to: '/payments', label: t('nav.cash'), icon: <IconCash size={18} /> },
        { to: '/employees', label: t('nav.employees'), icon: <IconUsers size={18} /> },
        { to: '/availability', label: t('nav.availability'), icon: <IconCalendarSearch size={18} /> },
        { to: '/scheduling', label: t('nav.scheduling'), icon: <IconCalendarCog size={18} /> },
        { to: '/service-areas', label: t('nav.coverage'), icon: <IconMap2 size={18} /> },
      ],
    },
    {
      title: t('navAdmin.title'),
      items: [
        { to: '/attendance', label: t('navAdmin.attendance'), icon: <IconClipboardCheck size={18} /> },
        { to: '/reports', label: t('navAdmin.reports'), icon: <IconReportAnalytics size={18} /> },
        { to: '/audit', label: t('navAdmin.audit'), icon: <IconHistory size={18} /> },
        { to: '/branding', label: t('navAdmin.branding'), icon: <IconBrush size={18} /> },
      ],
    },
    {
      title: t('navEngagement.title'),
      items: [
        { to: '/notifications', label: t('navEngagement.notifications'), icon: <IconBell size={18} /> },
        { to: '/coupons', label: t('navEngagement.coupons'), icon: <IconDiscount size={18} /> },
        { to: '/ratings', label: t('navEngagement.ratings'), icon: <IconStar size={18} /> },
        { to: '/contact', label: t('navEngagement.contact'), icon: <IconHeadset size={18} /> },
      ],
    },
    {
      title: t('nav.catalog'),
      items: [
        { to: '/catalog/packages', label: t('nav.packages'), icon: <IconPackage size={18} /> },
        { to: '/catalog/extras', label: t('nav.extras'), icon: <IconPlus size={18} /> },
        { to: '/catalog/categories', label: t('nav.serviceCategories'), icon: <IconCategory size={18} /> },
      ],
    },
    {
      title: t('nav.vehicles'),
      items: [
        { to: '/vehicles/categories', label: t('nav.vehicleCategories'), icon: <IconCar size={18} /> },
        { to: '/vehicles/makes', label: t('nav.makes'), icon: <IconTag size={18} /> },
        { to: '/vehicles/models', label: t('nav.models'), icon: <IconTag size={18} /> },
        { to: '/vehicles/colors', label: t('nav.colors'), icon: <IconPalette size={18} /> },
      ],
    },
  ];

  const isActive = (to: string) => (to === '/' ? location.pathname === '/' : location.pathname.startsWith(to));

  return (
    <AppShell header={{ height: 56 }} navbar={{ width: 250, breakpoint: 'sm', collapsed: { mobile: !opened } }} padding="md">
      <AppShell.Header>
        <Group h="100%" px="md" justify="space-between">
          <Group gap="sm">
            <Burger opened={opened} onClick={toggle} hiddenFrom="sm" size="sm" aria-label={t('app.menu')} />
            <img src={logoOf(branding)} alt="" height={32} width={32} style={{ objectFit: 'contain' }} />
            <Title order={4}>{branding.appName[i18n.language === 'ar' ? 'ar' : 'en']}</Title>
            <Text c="dimmed" size="sm">
              {t('app.admin')}
            </Text>
          </Group>
          <Group gap="xs">
            <Text size="sm" c="dimmed" visibleFrom="sm" dir="ltr">
              {session?.user.mobile}
            </Text>
            <LanguageToggle />
            <Button variant="subtle" size="compact-sm" color="red" leftSection={<IconLogout size={16} />} onClick={() => void signOut()}>
              {t('app.signOut')}
            </Button>
          </Group>
        </Group>
      </AppShell.Header>

      <AppShell.Navbar p="xs" aria-label={t('app.menu')}>
        <ScrollArea>
          {sections.map((section) => (
            <div key={section.title}>
              <Text size="xs" fw={700} c="dimmed" tt="uppercase" px="sm" pt="md" pb={4}>
                {section.title}
              </Text>
              {section.items.map((item) => (
                <NavLink
                  key={item.to}
                  component={RouterLink}
                  to={item.to}
                  label={item.label}
                  leftSection={item.icon}
                  active={isActive(item.to)}
                  onClick={close}
                />
              ))}
            </div>
          ))}
        </ScrollArea>
      </AppShell.Navbar>

      <AppShell.Main>
        <ErrorBoundary key={location.pathname}>
          <Outlet />
        </ErrorBoundary>
      </AppShell.Main>
    </AppShell>
  );
}
