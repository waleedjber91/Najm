import { Alert, Anchor, Button, Center, Group, Paper, PinInput, Stack, Text, TextInput, Title } from '@mantine/core';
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
    <Center mih="100vh" bg="gray.0" p="md">
      <Paper withBorder shadow="sm" p="xl" w={400} maw="100%">
        <Stack>
          <Group justify="space-between">
            <Group gap="sm">
              <img src={logo} alt="" height={48} width={48} style={{ objectFit: 'contain' }} />
              <Title order={3}>{appName}</Title>
            </Group>
            <LanguageToggle />
          </Group>
          <Text c="dimmed">{t('login.title')}</Text>

          {error && <Alert color="red">{error}</Alert>}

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
    </Center>
  );
}
