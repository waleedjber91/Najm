import {
  Alert,
  Badge,
  Box,
  Button,
  ColorInput,
  Grid,
  Group,
  SegmentedControl,
  SimpleGrid,
  Stack,
  Text,
  TextInput,
  ThemeIcon,
} from '@mantine/core';
import {
  IconAlertTriangle,
  IconCalendarEvent,
  IconCircleCheck,
  IconDeviceFloppy,
  IconDeviceMobile,
  IconId,
  IconLayoutDashboard,
  IconPalette,
  IconUsers,
} from '@tabler/icons-react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useState, type CSSProperties } from 'react';
import { useTranslation } from 'react-i18next';
import { api } from '../api/client';
import type { Branding } from '../api/types';
import { ErrorCard, LoadingSkeleton, PageHeader, SectionCard } from '../components/ui';
import { brandingKey, defaultLogo, shadesOf } from '../lib/branding';
import { notifyError, notifySaved } from '../lib/feedback';
import { formatDateTime } from '../lib/format';
import { contrastRatio, darkPrimary } from '../theme/theme';

const validHex = (hex: string) => /^#[0-9a-fA-F]{6}$/.test(hex);

/** Name, colour, logo and default language for the admin site and both apps. */
export function BrandingPage() {
  const { t } = useTranslation();
  const settings = useQuery({ queryKey: ['/admin/branding'], queryFn: () => api.get<Branding>('/admin/branding') });
  return (
    <>
      <PageHeader title={t('branding.title')} subtitle={t('branding.hint')} />
      {settings.isError ? (
        <ErrorCard message={settings.error.message} onRetry={() => void settings.refetch()} />
      ) : !settings.data ? (
        <LoadingSkeleton kind="cards" />
      ) : (
        <BrandingForm key={settings.data.updatedAt ?? 'default'} initial={settings.data} />
      )}
    </>
  );
}

function BrandingForm({ initial }: { initial: Branding }) {
  const { t } = useTranslation();
  const queryClient = useQueryClient();
  const [value, setValue] = useState(initial);
  const dirty = JSON.stringify(value) !== JSON.stringify(initial);

  const save = useMutation({
    mutationFn: () =>
      api.put<Branding>('/admin/branding', {
        appName: value.appName,
        primaryColor: value.primaryColor,
        logoUrl: value.logoUrl || null,
        defaultLanguage: value.defaultLanguage,
      }),
    onSuccess: (saved) => {
      queryClient.setQueryData(['/admin/branding'], saved);
      queryClient.setQueryData(brandingKey, saved);
      notifySaved();
    },
    onError: notifyError,
  });

  return (
    <form
      onSubmit={(e) => {
        e.preventDefault();
        save.mutate();
      }}
    >
      <Grid gap="md">
        <Grid.Col span={{ base: 12, lg: 5 }}>
          <Stack gap="md">
            <SectionCard title={t('branding.identity')} icon={<IconId size={18} />}>
              <Stack>
                <SimpleGrid cols={{ base: 1, sm: 2 }}>
                  <TextInput
                    label={t('branding.appNameAr')}
                    value={value.appName.ar}
                    onChange={(e) => setValue({ ...value, appName: { ...value.appName, ar: e.currentTarget.value } })}
                    maxLength={40}
                    required
                    dir="rtl"
                  />
                  <TextInput
                    label={t('branding.appNameEn')}
                    value={value.appName.en}
                    onChange={(e) => setValue({ ...value, appName: { ...value.appName, en: e.currentTarget.value } })}
                    maxLength={40}
                    required
                    dir="ltr"
                  />
                </SimpleGrid>
                <TextInput
                  label={t('branding.logoUrl')}
                  description={t('branding.logoHint')}
                  placeholder="https://…"
                  value={value.logoUrl ?? ''}
                  onChange={(e) => setValue({ ...value, logoUrl: e.currentTarget.value })}
                  type="url"
                  dir="ltr"
                />
                <div>
                  <Text size="sm" fw={500} mb={4}>
                    {t('branding.defaultLanguage')}
                  </Text>
                  <SegmentedControl
                    aria-label={t('branding.defaultLanguage')}
                    value={value.defaultLanguage}
                    onChange={(v) => setValue({ ...value, defaultLanguage: v as 'ar' | 'en' })}
                    data={[
                      { value: 'ar', label: t('branding.arabic') },
                      { value: 'en', label: t('branding.english') },
                    ]}
                  />
                </div>
              </Stack>
            </SectionCard>
            <SectionCard title={t('branding.colour')} icon={<IconPalette size={18} />}>
              <Stack>
                <ColorInput
                  label={t('branding.primaryColor')}
                  value={value.primaryColor}
                  onChange={(primaryColor) => setValue({ ...value, primaryColor })}
                  format="hex"
                  swatches={['#0B1F3A', '#0B5FFF', '#0E7C66', '#1F2937', '#7C3AED', '#D97706', '#DC2626']}
                  dir="ltr"
                />
                <ContrastCheck color={value.primaryColor} />
              </Stack>
            </SectionCard>
            <Group justify="space-between">
              <Text size="xs" c={dirty ? 'orange' : 'dimmed'}>
                {dirty
                  ? t('common.unsavedChanges')
                  : initial.updatedAt && t('branding.lastSaved', { date: formatDateTime(initial.updatedAt) })}
              </Text>
              <Button type="submit" loading={save.isPending} leftSection={<IconDeviceFloppy size={16} />}>
                {t('common.save')}
              </Button>
            </Group>
          </Stack>
        </Grid.Col>
        <Grid.Col span={{ base: 12, lg: 7 }}>
          <Box pos="sticky" top="calc(var(--app-shell-header-height, 60px) + var(--mantine-spacing-md))">
            <Preview value={value} />
          </Box>
        </Grid.Col>
      </Grid>
    </form>
  );
}

/** Contrast of white text on the colour (buttons) and of the colour on white (links, outlines), against WCAG AA. */
function ContrastCheck({ color }: { color: string }) {
  const { t } = useTranslation();
  if (!validHex(color)) return null;
  const onColor = contrastRatio('#FFFFFF', color);
  const dark = darkPrimary(color);
  const onDark = contrastRatio(dark, '#0E1626');
  const rows = [
    { label: t('branding.textOnColour'), ratio: onColor, need: 4.5 },
    { label: t('branding.colourOnLight'), ratio: onColor, need: 3 /* the same pair; non-text UI needs 3:1 */ },
    { label: t('branding.colourOnDark'), ratio: onDark, need: 3 },
  ];
  const failing = rows.filter((r) => r.ratio < r.need);
  return (
    <Stack gap="xs">
      {rows.map((r) => {
        const ok = r.ratio >= r.need;
        return (
          <Group key={r.label} justify="space-between" wrap="nowrap" gap="sm">
            <Text size="sm">{r.label}</Text>
            <Group gap={6} wrap="nowrap">
              <Text size="sm" fw={600} className="tabular" dir="ltr">
                {r.ratio.toFixed(1)}:1
              </Text>
              <Badge
                color={ok ? 'green' : 'orange'}
                variant="light"
                leftSection={ok ? <IconCircleCheck size={12} /> : <IconAlertTriangle size={12} />}
              >
                {ok ? t('branding.passes') : t('branding.low')}
              </Badge>
            </Group>
          </Group>
        );
      })}
      {failing.length > 0 && (
        <Alert color="orange" variant="light" icon={<IconAlertTriangle size={18} />} title={t('branding.contrastWarning')}>
          {t('branding.contrastWarningHint')}
        </Alert>
      )}
    </Stack>
  );
}

/** The colour, name and logo on a sketch of the admin site (light and dark) and the customer app. */
function Preview({ value }: { value: Branding }) {
  const { t } = useTranslation();
  const [scheme, setScheme] = useState<'light' | 'dark'>('light');
  const base = validHex(value.primaryColor) ? value.primaryColor : '#0B1F3A';
  const primary = scheme === 'dark' ? darkPrimary(base) : base;
  const shades = shadesOf(primary);
  const logo = value.logoUrl?.startsWith('https://') ? value.logoUrl : defaultLogo;
  const textOn = contrastRatio('#FFFFFF', primary) >= 3 ? '#FFFFFF' : '#0B1220';
  const p =
    scheme === 'dark'
      ? { page: '#0E1626', surface: '#131C2E', border: '#33405A', text: '#E2E8F0', dim: '#8592A6', tint: `${primary}33` }
      : { page: '#F1F5F9', surface: '#FFFFFF', border: '#E2E8F0', text: '#0F172A', dim: '#64748B', tint: shades[0] };
  const box: CSSProperties = { background: p.surface, border: `1px solid ${p.border}`, borderRadius: 10 };

  return (
    <SectionCard
      title={t('branding.preview')}
      description={t('branding.previewHint')}
      icon={<IconLayoutDashboard size={18} />}
      actions={
        <SegmentedControl
          size="xs"
          aria-label={t('branding.previewScheme')}
          value={scheme}
          onChange={(v) => setScheme(v as 'light' | 'dark')}
          data={[
            { value: 'light', label: t('branding.light') },
            { value: 'dark', label: t('branding.dark') },
          ]}
        />
      }
    >
      <Group align="stretch" gap="md" wrap="wrap" aria-hidden>
        {/* Admin site */}
        <Box
          style={{
            flex: '1 1 320px',
            background: p.page,
            borderRadius: 12,
            overflow: 'hidden',
            border: `1px solid ${p.border}`,
            color: p.text,
          }}
        >
          <Group h={44} px="sm" justify="space-between" style={{ background: p.surface, borderBottom: `1px solid ${p.border}` }}>
            <Group gap={8}>
              <img src={logo} alt="" width={26} height={26} style={{ objectFit: 'contain', borderRadius: 6 }} />
              <Text fw={700} size="sm">
                {value.appName.en || '—'}
              </Text>
            </Group>
            <Box px={10} py={4} style={{ background: primary, color: textOn, borderRadius: 8, fontSize: 12, fontWeight: 600 }}>
              + {t('bookings.new')}
            </Box>
          </Group>
          <Group align="stretch" gap={0} wrap="nowrap">
            <Stack gap={4} p={8} w={150} style={{ background: p.surface, borderInlineEnd: `1px solid ${p.border}` }}>
              {[
                { icon: IconLayoutDashboard, label: t('nav.dashboard'), active: true },
                { icon: IconCalendarEvent, label: t('nav.bookings') },
                { icon: IconUsers, label: t('nav.customers') },
              ].map((item) => (
                <Group
                  key={item.label}
                  gap={6}
                  px={8}
                  py={6}
                  wrap="nowrap"
                  style={{
                    borderRadius: 8,
                    background: item.active ? p.tint : undefined,
                    color: item.active ? (scheme === 'dark' ? primary : shades[7]) : p.dim,
                    fontWeight: item.active ? 600 : 400,
                  }}
                >
                  <item.icon size={14} />
                  <Text size="xs" truncate inherit>
                    {item.label}
                  </Text>
                </Group>
              ))}
            </Stack>
            <Stack gap={8} p={10} style={{ flex: 1 }}>
              <Box p={10} style={box}>
                <Text size="xs" c={p.dim}>
                  {t('dashboard.todayBookings')}
                </Text>
                <Text fw={700} fz={22} c={p.text}>
                  24
                </Text>
                <Box h={6} mt={6} style={{ background: p.border, borderRadius: 4 }}>
                  <Box h={6} w="62%" style={{ background: primary, borderRadius: 4 }} />
                </Box>
              </Box>
              <Group gap={6}>
                <Box
                  px={10}
                  py={5}
                  style={{ background: primary, color: textOn, borderRadius: 8, fontSize: 12, fontWeight: 600 }}
                >
                  {t('common.save')}
                </Box>
                <Box
                  px={10}
                  py={5}
                  style={{
                    background: p.tint,
                    color: scheme === 'dark' ? primary : shades[7],
                    borderRadius: 8,
                    fontSize: 12,
                    fontWeight: 600,
                  }}
                >
                  {t('common.edit')}
                </Box>
                <Text size="xs" fw={600} style={{ color: primary, textDecoration: 'underline' }}>
                  NJM-1042
                </Text>
              </Group>
            </Stack>
          </Group>
        </Box>

        {/* Customer app */}
        <Box
          w={190}
          style={{
            flex: 'none',
            margin: '0 auto',
            border: `6px solid ${scheme === 'dark' ? '#33405A' : '#0F172A'}`,
            borderRadius: 26,
            overflow: 'hidden',
            background: p.page,
            color: p.text,
          }}
          dir={value.defaultLanguage === 'ar' ? 'rtl' : 'ltr'}
        >
          <Stack gap={6} p={12} pt={16} style={{ background: primary, color: textOn }}>
            <Group gap={6} wrap="nowrap">
              <img
                src={logo}
                alt=""
                width={28}
                height={28}
                style={{ objectFit: 'contain', borderRadius: 6, background: '#fff' }}
              />
              <Text fw={700} size="sm" inherit truncate>
                {(value.defaultLanguage === 'ar' ? value.appName.ar : value.appName.en) || '—'}
              </Text>
            </Group>
          </Stack>
          <Stack gap={8} p={10}>
            {[0, 1].map((i) => (
              <Box key={i} p={8} style={box}>
                <Box h={8} w="70%" mb={6} style={{ background: p.border, borderRadius: 4 }} />
                <Box h={6} w="45%" style={{ background: p.border, borderRadius: 4 }} />
              </Box>
            ))}
            <Box
              py={8}
              ta="center"
              style={{ background: primary, color: textOn, borderRadius: 10, fontSize: 12, fontWeight: 700 }}
            >
              {value.defaultLanguage === 'ar' ? 'احجز الآن' : 'Book now'}
            </Box>
            <Group justify="center" gap={4} mt={2}>
              <IconDeviceMobile size={12} color={p.dim} />
              <Text size="10px" c={p.dim}>
                {t('branding.customerApp')}
              </Text>
            </Group>
          </Stack>
        </Box>
      </Group>
      <Group gap="xs" mt="md">
        {shades.map((c, i) => (
          <ThemeIcon key={i} size={22} radius="sm" style={{ background: c, border: '1px solid var(--app-border)' }} aria-hidden>
            <span />
          </ThemeIcon>
        ))}
        <Text size="xs" c="dimmed" dir="ltr">
          {primary.toUpperCase()}
        </Text>
      </Group>
    </SectionCard>
  );
}
