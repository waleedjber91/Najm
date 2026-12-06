import {
  IconBell,
  IconBrush,
  IconCalendarCog,
  IconCalendarEvent,
  IconCalendarSearch,
  IconCar,
  IconCash,
  IconCategory,
  IconClipboardCheck,
  IconDiscount,
  IconHeadset,
  IconHistory,
  IconLayoutDashboard,
  IconMap2,
  IconPackage,
  IconPalette,
  IconPlus,
  IconReportAnalytics,
  IconStar,
  IconTag,
  IconUserCircle,
  IconUsers,
  type Icon,
} from '@tabler/icons-react';
import { useTranslation } from 'react-i18next';

export interface NavItem {
  to: string;
  label: string;
  icon: Icon;
  /** Shows a live count badge. */
  badge?: 'attention' | 'attendance';
}

export interface NavSection {
  key: string;
  title: string;
  icon: Icon;
  items: NavItem[];
}

/** The sidebar, daily work first. Also feeds the breadcrumbs and the ⌘K palette. */
export function useNavSections(): NavSection[] {
  const { t } = useTranslation();
  return [
    {
      key: 'operations',
      title: t('nav.operations'),
      icon: IconLayoutDashboard,
      items: [
        { to: '/', label: t('nav.dashboard'), icon: IconLayoutDashboard },
        { to: '/bookings', label: t('nav.bookings'), icon: IconCalendarEvent, badge: 'attention' },
        { to: '/customers', label: t('nav.customers'), icon: IconUserCircle },
        { to: '/payments', label: t('nav.cash'), icon: IconCash },
        { to: '/employees', label: t('nav.employees'), icon: IconUsers },
        { to: '/availability', label: t('nav.availability'), icon: IconCalendarSearch },
        { to: '/scheduling', label: t('nav.scheduling'), icon: IconCalendarCog },
        { to: '/service-areas', label: t('nav.coverage'), icon: IconMap2 },
      ],
    },
    {
      key: 'engagement',
      title: t('navEngagement.title'),
      icon: IconBell,
      items: [
        { to: '/notifications', label: t('navEngagement.notifications'), icon: IconBell },
        { to: '/coupons', label: t('navEngagement.coupons'), icon: IconDiscount },
        { to: '/ratings', label: t('navEngagement.ratings'), icon: IconStar },
        { to: '/contact', label: t('navEngagement.contact'), icon: IconHeadset },
      ],
    },
    {
      key: 'catalog',
      title: t('nav.catalog'),
      icon: IconPackage,
      items: [
        { to: '/catalog/packages', label: t('nav.packages'), icon: IconPackage },
        { to: '/catalog/extras', label: t('nav.extras'), icon: IconPlus },
        { to: '/catalog/categories', label: t('nav.serviceCategories'), icon: IconCategory },
      ],
    },
    {
      key: 'vehicles',
      title: t('nav.vehicles'),
      icon: IconCar,
      items: [
        { to: '/vehicles/categories', label: t('nav.vehicleCategories'), icon: IconCar },
        { to: '/vehicles/makes', label: t('nav.makes'), icon: IconTag },
        { to: '/vehicles/models', label: t('nav.models'), icon: IconTag },
        { to: '/vehicles/colors', label: t('nav.colors'), icon: IconPalette },
      ],
    },
    {
      key: 'administration',
      title: t('navAdmin.title'),
      icon: IconReportAnalytics,
      items: [
        { to: '/attendance', label: t('navAdmin.attendance'), icon: IconClipboardCheck, badge: 'attendance' },
        { to: '/reports', label: t('navAdmin.reports'), icon: IconReportAnalytics },
        { to: '/audit', label: t('navAdmin.audit'), icon: IconHistory },
        { to: '/branding', label: t('navAdmin.branding'), icon: IconBrush },
      ],
    },
  ];
}

export function isActivePath(pathname: string, to: string): boolean {
  return to === '/' ? pathname === '/' : pathname === to || pathname.startsWith(`${to}/`);
}

/** The section and item a path belongs to (the longest matching item). */
export function findNav(sections: NavSection[], pathname: string): { section: NavSection; item: NavItem } | null {
  let best: { section: NavSection; item: NavItem } | null = null;
  for (const section of sections) {
    for (const item of section.items) {
      if (isActivePath(pathname, item.to) && (!best || item.to.length > best.item.to.length)) {
        best = { section, item };
      }
    }
  }
  return best;
}
