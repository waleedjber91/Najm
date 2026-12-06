import {
  Alert,
  Anchor,
  Box,
  Button,
  Center,
  Group,
  Paper,
  PinInput,
  Stack,
  Text,
  TextInput,
  ThemeIcon,
  Title,
} from '@mantine/core';
import {
  IconBrandWhatsapp,
  IconCash,
  IconDeviceMobile,
  IconLayoutKanban,
  IconShieldLock,
  IconUsersGroup,
} from '@tabler/icons-react';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Navigate } from 'react-router';
import { requestCode, signOut, useSession, verifyCode } from '../auth/auth';
import { logoOf, useAppName, useBranding } from '../lib/branding';
import { LanguageToggle } from '../layout/AdminLayout';

export function LoginPage() {
  const { t } = useTranslation();
  const appName = useAppName();
  const logo = logoOf(useBranding());
  const session = useSession();
  const [mobile, setMobile] = useState('');
  const [code, setCode] = useState('');
  const [step, setStep] = useState<'mobile' | 'code'>('mobile');
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

  if (session?.user.role === 'Admin') {
    return <Navigate to="/" replace />;
  }

  async function run(action: () => Promise<void>) {
    setBusy(true);
    setError(null);
    try {
      await action();
    } catch (e) {
      setError(e instanceof Error ? e.message : String(e));
    } finally {
      setBusy(false);
    }
  }

  const send = () =>
    run(async () => {
      await requestCode(mobile);
      setCode('');
      setStep('code');
    });

  const verify = (value = code) =>
    run(async () => {
      const user = await verifyCode(mobile, value);
      if (user.role !== 'Admin') {
        await signOut();
        throw new Error(t('login.notAdmin'));
      }
    });

  return (
    <Box mih="100vh" style={{ display: 'flex', background: 'var(--app-page-bg)' }}>
      {/* Brand panel (hidden on small screens). */}
      <Box
        visibleFrom="md"
        p={48}
        style={{
          flex: '0 0 44%',
          display: 'flex',
          flexDirection: 'column',
          justifyContent: 'space-between',
          color: 'var(--mantine-primary-color-contrast)',
          background:
            'radial-gradient(120% 80% at 100% 0%, color-mix(in srgb, var(--mantine-primary-color-filled) 70%, white) 0%, var(--mantine-primary-color-filled) 45%, color-mix(in srgb, var(--mantine-primary-color-filled) 70%, black) 100%)',
        }}
      >
        <Group gap="sm">
          <img
            src={logo}
            alt=""
            height={52}
            width={52}
            style={{ objectFit: 'contain', borderRadius: 12, background: 'white', padding: 4 }}
          />
          <Text fw={700} fz={24} inherit>
            {appName}
          </Text>
        </Group>
        <Stack gap="lg" maw={420}>
          <Title order={1} fz={34} lh={1.25} c="inherit">
            {t('login.tagline')}
          </Title>
          <Stack gap="sm">
            {[
              { icon: IconLayoutKanban, label: t('login.point1') },
              { icon: IconUsersGroup, label: t('login.point2') },
              { icon: IconCash, label: t('login.point3') },
            ].map((point) => (
              <Group key={point.label} gap="sm" wrap="nowrap">
                <ThemeIcon variant="white" radius="xl" size={34} c="var(--mantine-primary-color-filled)">
                  <point.icon size={18} />
                </ThemeIcon>
                <Text inherit fz="md" style={{ opacity: 0.95 }}>
                  {point.label}
                </Text>
              </Group>
            ))}
          </Stack>
        </Stack>
        <Text size="xs" inherit style={{ opacity: 0.75 }}>
          {t('login.footer')}
        </Text>
      </Box>

      {/* Sign-in form. */}
      <Center style={{ flex: 1 }} p="md">
        <Stack w={400} maw="100%" gap="lg">
          <Group justify="space-between">
            <Group gap="sm" hiddenFrom="md">
              <img src={logo} alt="" height={40} width={40} style={{ objectFit: 'contain' }} />
              <Text fw={700} fz="lg">
                {appName}
              </Text>
            </Group>
            <Box visibleFrom="md" />
            <LanguageToggle />
          </Group>
          <Paper
            p="xl"
            radius="lg"
            shadow="md"
            withBorder
            style={{ background: 'var(--app-surface)', borderColor: 'var(--app-border)' }}
          >
            <Stack>
              <Group gap="sm" wrap="nowrap">
                <ThemeIcon variant="light" radius="md" size={40}>
                  {step === 'mobile' ? <IconDeviceMobile size={20} /> : <IconShieldLock size={20} />}
                </ThemeIcon>
                <div>
                  <Title order={3}>{step === 'mobile' ? t('login.welcome') : t('login.code')}</Title>
                  <Text c="dimmed" size="sm">
                    {t('login.title')}
                  </Text>
                </div>
              </Group>

              {error && (
                <Alert color="red" variant="light" role="alert">
                  {error}
                </Alert>
              )}

              {step === 'mobile' ? (
                <form
                  onSubmit={(e) => {
                    e.preventDefault();
                    void send();
                  }}
                >
                  <Stack>
                    <TextInput
                      label={t('login.mobile')}
                      description={t('login.mobileHint')}
                      value={mobile}
                      onChange={(e) => setMobile(e.currentTarget.value)}
                      inputMode="tel"
                      autoComplete="tel"
                      dir="ltr"
                      required
                      autoFocus
                    />
                    <Button type="submit" loading={busy} disabled={!mobile.trim()}>
                      {t('login.sendCode')}
                    </Button>
                  </Stack>
                </form>
              ) : (
                <form
                  onSubmit={(e) => {
                    e.preventDefault();
                    void verify();
                  }}
                >
                  <Stack>
                    <Text size="sm">{t('login.codeSent', { mobile })}</Text>
                    <Center dir="ltr">
                      <PinInput
                        length={6}
                        type="number"
                        oneTimeCode
                        autoFocus
                        value={code}
                        onChange={setCode}
                        onComplete={(value) => void verify(value)}
                      />
                    </Center>
                    <Button type="submit" loading={busy} disabled={code.length !== 6}>
                      {t('login.verify')}
                    </Button>
                    <Anchor component="button" type="button" size="sm" onClick={() => setStep('mobile')}>
                      {t('login.changeNumber')}
                    </Anchor>
                  </Stack>
                </form>
              )}
            </Stack>
          </Paper>
          <Group gap={6} justify="center">
            <IconBrandWhatsapp size={14} color="var(--mantine-color-dimmed)" aria-hidden />
            <Text size="xs" c="dimmed">
              {t('login.whatsAppNote')}
            </Text>
          </Group>
        </Stack>
      </Center>
    </Box>
  );
}
