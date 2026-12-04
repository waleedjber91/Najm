import { Button, Center, Stack, Text, Title } from '@mantine/core';
import { Component, type ErrorInfo, type ReactNode } from 'react';
import { Link } from 'react-router';
import i18n from '../i18n';

export function NotFoundPage() {
  return (
    <Center py={80}>
      <Stack align="center" gap="sm">
        <Title order={1} c="dimmed">
          404
        </Title>
        <Title order={3}>{i18n.t('errors.notFound')}</Title>
        <Text c="dimmed">{i18n.t('errors.notFoundHint')}</Text>
        <Button component={Link} to="/">
          {i18n.t('errors.goHome')}
        </Button>
      </Stack>
    </Center>
  );
}

/**
 * Catches rendering errors so one broken page does not blank the whole admin site.
 * Give it a `key` (e.g. the path) to clear the error when the admin navigates elsewhere.
 */
export class ErrorBoundary extends Component<{ children: ReactNode }, { error: Error | null }> {
  state: { error: Error | null } = { error: null };

  static getDerivedStateFromError(error: Error) {
    return { error };
  }

  componentDidCatch(error: Error, info: ErrorInfo) {
    console.error('Admin page crashed', error, info.componentStack);
  }

  render() {
    if (!this.state.error) {
      return this.props.children;
    }
    return (
      <Center py={80} role="alert">
        <Stack align="center" gap="sm" maw={480}>
          <Title order={3}>{i18n.t('errors.crashed')}</Title>
          <Text c="dimmed" ta="center">
            {i18n.t('errors.crashedHint')}
          </Text>
          <Text size="xs" c="dimmed" ff="monospace" dir="ltr">
            {this.state.error.message}
          </Text>
          <Button onClick={() => window.location.reload()}>{i18n.t('errors.reload')}</Button>
        </Stack>
      </Center>
    );
  }
}
