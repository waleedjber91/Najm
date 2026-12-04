/**
 * Built-in fallback name. The real name, colour and logo come from the server (Administration → Branding);
 * see lib/branding.ts. Do not hard-code the product name anywhere else.
 */
export const brand = {
  name: { en: 'Najm', ar: 'نجم' },
} as const;

/** Business time zone used for every displayed or entered date/time. */
export const businessTimeZone = 'Asia/Amman';

/** Map defaults (Amman). */
export const mapDefaults = { center: [31.95, 35.91] as [number, number], zoom: 12 };

export const apiBaseUrl = (import.meta.env.VITE_API_BASE_URL as string | undefined) ?? '';
