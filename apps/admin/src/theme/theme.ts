import {
  Badge,
  Button,
  Card,
  Drawer,
  Menu,
  Modal,
  MultiSelect,
  NavLink,
  Notification,
  NumberInput,
  Paper,
  Select,
  Table,
  Tabs,
  TextInput,
  Textarea,
  Tooltip,
  createTheme,
  virtualColor,
  type CSSVariablesResolver,
  type MantineColorsTuple,
  type MantineThemeOverride,
} from '@mantine/core';
import { DatePickerInput } from '@mantine/dates';
import { shadesOf } from '../lib/branding';

/** Star gold: highlights, the active navigation edge and ratings. Always paired with dark text. */
export const gold: MantineColorsTuple = [
  '#fff8e1',
  '#ffefb8',
  '#ffe48a',
  '#ffd95c',
  '#ffcf33',
  '#fbc21a',
  '#f5b700',
  '#d29d00',
  '#ad8100',
  '#886500',
];

export const fontFamily =
  '"IBM Plex Sans Arabic", -apple-system, BlinkMacSystemFont, "Segoe UI", "Geeza Pro", "Noto Sans Arabic", Tahoma, Roboto, sans-serif';

export const monoFamily = 'ui-monospace, "SF Mono", SFMono-Regular, Menlo, Consolas, monospace';

/**
 * Page background, card surface and a few app colours as CSS variables, so custom styles work in both colour
 * schemes: `var(--app-page-bg)`, `var(--app-surface)`, `var(--app-border)`, `var(--app-gold)`, `var(--app-on-gold)`.
 */
export const cssVariablesResolver: CSSVariablesResolver = (theme) => ({
  variables: {
    '--app-gold': theme.colors.gold[6],
    '--app-on-gold': '#0F172A',
    '--app-mono': monoFamily,
  },
  light: {
    '--app-page-bg': '#F5F7FA',
    '--app-surface': theme.white,
    '--app-surface-muted': '#F8FAFC',
    '--app-border': '#E2E8F0',
    '--app-nav-bg': theme.white,
  },
  dark: {
    '--app-page-bg': theme.colors.dark[8],
    '--app-surface': theme.colors.dark[7],
    '--app-surface-muted': theme.colors.dark[6],
    '--app-border': theme.colors.dark[4],
    '--app-nav-bg': theme.colors.dark[7],
  },
});

const controlSize = { size: 'sm' } as const;

function luminance(hex: string): number {
  const [r, g, b] = [1, 3, 5].map((i) => {
    const c = parseInt(hex.slice(i, i + 2), 16) / 255;
    return c <= 0.03928 ? c / 12.92 : ((c + 0.055) / 1.055) ** 2.4;
  });
  return 0.2126 * r + 0.7152 * g + 0.0722 * b;
}

/** WCAG contrast ratio between two #rrggbb colours (1 to 21). */
export function contrastRatio(a: string, b: string): number {
  const [hi, lo] = [luminance(a), luminance(b)].sort((x, y) => y - x);
  return (hi + 0.05) / (lo + 0.05);
}

function mixHex(a: string, b: string, amount: number): string {
  const ch = (hex: string) => [1, 3, 5].map((i) => parseInt(hex.slice(i, i + 2), 16));
  const [x, y] = [ch(a), ch(b)];
  return `#${x.map((c, i) => Math.round(c + (y[i] - c) * amount).toString(16).padStart(2, '0')).join('')}`;
}

/**
 * The brand colour for dark mode: a dark brand colour (such as navy) is moved toward water blue until it stands
 * out on the dark background, so it keeps its hue instead of turning grey (same rule as the customer app).
 */
export function darkPrimary(hex: string): string {
  if (!/^#[0-9a-fA-F]{6}$/.test(hex)) return hex;
  let c = hex;
  for (let i = 0; i < 12 && luminance(c) < 0.22; i++) c = mixHex(c, '#2EC4F1', 0.2);
  return c;
}

/** The admin theme: the primary colour comes from Branding (set by admins), everything else from here. */
export function buildTheme(primaryHex: string): MantineThemeOverride {
  return createTheme({
    primaryColor: 'brand',
    primaryShade: 6,
    autoContrast: true,
    colors: {
      brandLight: shadesOf(primaryHex),
      brandDark: shadesOf(darkPrimary(primaryHex)),
      // "brand" follows the colour scheme (see darkPrimary).
      brand: virtualColor({ name: 'brand', light: 'brandLight', dark: 'brandDark' }),
      gold,
      // Slate-navy dark mode (instead of neutral grey), matching the customer app's dark theme.
      dark: ['#C9D1DC', '#A7B3C6', '#8592A6', '#5B6A82', '#33405A', '#26324A', '#1B2640', '#131C2E', '#0E1626', '#0B1220'],
    },
    fontFamily,
    fontFamilyMonospace: monoFamily,
    headings: { fontFamily, fontWeight: '700', sizes: { h1: { fontSize: '1.75rem' }, h2: { fontSize: '1.5rem' }, h3: { fontSize: '1.2rem' } } },
    defaultRadius: 'md',
    radius: { xs: '4px', sm: '6px', md: '10px', lg: '14px', xl: '20px' },
    spacing: { xs: '8px', sm: '12px', md: '16px', lg: '24px', xl: '32px' },
    shadows: {
      xs: '0 1px 2px rgba(15, 23, 42, 0.04)',
      sm: '0 1px 3px rgba(15, 23, 42, 0.06), 0 1px 2px rgba(15, 23, 42, 0.04)',
      md: '0 4px 12px rgba(15, 23, 42, 0.08)',
      lg: '0 12px 32px rgba(15, 23, 42, 0.12)',
      xl: '0 20px 48px rgba(15, 23, 42, 0.16)',
    },
    cursorType: 'pointer',
    components: {
      Card: Card.extend({
        defaultProps: { withBorder: true, radius: 'lg', shadow: 'xs', padding: 'lg' },
        styles: { root: { backgroundColor: 'var(--app-surface)', borderColor: 'var(--app-border)' } },
      }),
      Paper: Paper.extend({ defaultProps: { radius: 'lg' } }),
      Table: Table.extend({
        defaultProps: { highlightOnHover: true, verticalSpacing: 'sm', horizontalSpacing: 'md', striped: false },
        styles: {
          th: {
            fontSize: 'var(--mantine-font-size-xs)',
            fontWeight: 600,
            color: 'var(--mantine-color-dimmed)',
            whiteSpace: 'nowrap',
          },
          td: { fontVariantNumeric: 'tabular-nums' },
        },
      }),
      Badge: Badge.extend({ defaultProps: { variant: 'light', radius: 'sm' }, styles: { root: { textTransform: 'none' } } }),
      Button: Button.extend({ defaultProps: { radius: 'md' } }),
      TextInput: TextInput.extend({ defaultProps: controlSize }),
      NumberInput: NumberInput.extend({ defaultProps: controlSize }),
      Textarea: Textarea.extend({ defaultProps: controlSize }),
      Select: Select.extend({ defaultProps: controlSize }),
      MultiSelect: MultiSelect.extend({ defaultProps: controlSize }),
      DatePickerInput: DatePickerInput.extend({ defaultProps: controlSize }),
      Modal: Modal.extend({
        defaultProps: { radius: 'lg', overlayProps: { backgroundOpacity: 0.45, blur: 3 }, centered: true },
      }),
      Drawer: Drawer.extend({ defaultProps: { overlayProps: { backgroundOpacity: 0.45, blur: 3 } } }),
      NavLink: NavLink.extend({ styles: { root: { borderRadius: 'var(--mantine-radius-md)' }, label: { fontWeight: 500 } } }),
      Tabs: Tabs.extend({ styles: { tab: { fontWeight: 500 } } }),
      Notification: Notification.extend({ defaultProps: { radius: 'md', withBorder: true } }),
      Menu: Menu.extend({ defaultProps: { radius: 'md', shadow: 'md' } }),
      Tooltip: Tooltip.extend({ defaultProps: { withArrow: true, openDelay: 200 } }),
    },
    other: {
      /** Widest page content, in px. */
      pageMaxWidth: 1440,
    },
  });
}
