import type { MantineColorsTuple } from '@mantine/core';
import { useQuery } from '@tanstack/react-query';
import { useTranslation } from 'react-i18next';
import { api } from '../api/client';
import type { Branding } from '../api/types';
import { brand } from '../config/brand';

export const brandingKey = ['/branding'];

/** Built-in branding, used until the server's arrives (and if it cannot be loaded). */
export const defaultBranding: Branding = {
  appName: brand.name,
  primaryColor: '#0B5FFF',
  logoUrl: null,
  defaultLanguage: 'ar',
  updatedAt: null,
};

/** The bundled Najm logo (public/logo.png), shown when no logo URL is set in Branding. */
export const defaultLogo = '/logo.png';

/** The logo to show: the one set in Branding, or the bundled one. */
export function logoOf(branding: Branding): string {
  return branding.logoUrl ?? defaultLogo;
}

/** The product's branding from the server (public, rarely changes). */
export function useBranding(): Branding {
  const result = useQuery({
    queryKey: brandingKey,
    queryFn: () => api.get<Branding>('/branding'),
    staleTime: 10 * 60_000,
    retry: false,
  });
  return result.data ?? defaultBranding;
}

/** The app name in the current UI language. */
export function useAppName(): string {
  const { i18n } = useTranslation();
  const branding = useBranding();
  return branding.appName[i18n.language === 'ar' ? 'ar' : 'en'];
}

function mix(hex: string, target: number, amount: number): string {
  const channels = [1, 3, 5].map((i) => parseInt(hex.slice(i, i + 2), 16));
  return `#${channels
    .map((c) => Math.round(c + (target - c) * amount))
    .map((c) => c.toString(16).padStart(2, '0'))
    .join('')}`;
}

/** Ten Mantine shades around a colour: index 6 (the default filled shade) is the colour itself. */
export function shadesOf(hex: string): MantineColorsTuple {
  const color = /^#[0-9a-fA-F]{6}$/.test(hex) ? hex : defaultBranding.primaryColor;
  return [
    mix(color, 255, 0.92),
    mix(color, 255, 0.82),
    mix(color, 255, 0.64),
    mix(color, 255, 0.46),
    mix(color, 255, 0.3),
    mix(color, 255, 0.14),
    color,
    mix(color, 0, 0.12),
    mix(color, 0, 0.24),
    mix(color, 0, 0.36),
  ] as unknown as MantineColorsTuple;
}
