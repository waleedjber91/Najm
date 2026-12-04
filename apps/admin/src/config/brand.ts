import type { MantineColorsTuple } from '@mantine/core';

/**
 * Branding lives here only (name, colours, contact). The product name is temporary: do not hard-code it
 * anywhere else.
 */
export const brand = {
  name: { en: 'Najm', ar: 'نجم' },
  primaryColor: 'brand',
  colors: {
    brand: [
      '#e6f4ff', '#cfe4ff', '#9ec6fb', '#69a7f7', '#3d8cf3',
      '#217bf2', '#0b72f2', '#0060d8', '#0055c2', '#0049ac',
    ] satisfies MantineColorsTuple,
  },
} as const;

/** Business time zone used for every displayed or entered date/time. */
export const businessTimeZone = 'Asia/Amman';

/** Map defaults (Amman). */
export const mapDefaults = { center: [31.95, 35.91] as [number, number], zoom: 12 };

export const apiBaseUrl = (import.meta.env.VITE_API_BASE_URL as string | undefined) ?? '';
