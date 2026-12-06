import { Button, Card, Group, SimpleGrid, Skeleton, Stack, Text, ThemeIcon } from '@mantine/core';
import { IconAlertTriangle, IconRefresh } from '@tabler/icons-react';
import type { UseQueryResult } from '@tanstack/react-query';
import type { ReactNode } from 'react';
import { useTranslation } from 'react-i18next';
import { EmptyState } from './EmptyState';

export type SkeletonKind = 'lines' | 'table' | 'cards';

/** Placeholder shapes shown while data loads. */
export function LoadingSkeleton({ kind = 'lines' }: { kind?: SkeletonKind }) {
  if (kind === 'cards') {
    return (
      <SimpleGrid cols={{ base: 1, sm: 2, lg: 3 }}>
        {Array.from({ length: 6 }, (_, i) => (
          <Skeleton key={i} h={140} radius="lg" />
        ))}
      </SimpleGrid>
    );
  }
  if (kind === 'table') {
    return (
      <Card padding="md">
        <Stack gap="md">
          <Skeleton h={14} w="30%" />
          {Array.from({ length: 7 }, (_, i) => (
            <Group key={i} gap="md" wrap="nowrap">
              <Skeleton h={12} w="18%" />
              <Skeleton h={12} w="28%" />
              <Skeleton h={12} w="22%" />
              <Skeleton h={12} w="12%" ms="auto" />
            </Group>
          ))}
        </Stack>
      </Card>
    );
  }
  return (
    <Stack gap="sm" py="md" aria-busy>
      <Skeleton h={16} w="40%" />
      <Skeleton h={12} />
      <Skeleton h={12} w="90%" />
      <Skeleton h={12} w="75%" />
    </Stack>
  );
}

/** A friendly load error with Retry. */
export function ErrorCard({ message, onRetry }: { message?: string; onRetry?: () => void }) {
  const { t } = useTranslation();
  return (
    <Card padding="lg" role="alert">
      <Group align="flex-start" wrap="nowrap">
        <ThemeIcon color="red" variant="light" size={40} radius="xl">
          <IconAlertTriangle size={20} />
        </ThemeIcon>
        <Stack gap={4} style={{ flex: 1 }}>
          <Text fw={600}>{t('common.loadError')}</Text>
          <Text size="sm" c="dimmed">
            {message || t('common.loadErrorHint')}
          </Text>
          {onRetry && (
            <Button mt={6} size="xs" variant="light" w="fit-content" leftSection={<IconRefresh size={14} />} onClick={onRetry}>
              {t('common.retry')}
            </Button>
          )}
        </Stack>
      </Group>
    </Card>
  );
}

/** Renders loading (skeletons) / error / empty states for a query, otherwise its children. */
export function QueryState<T>({
  query,
  children,
  isEmpty,
  skeleton = 'lines',
  empty,
}: {
  query: UseQueryResult<T>;
  children: (data: T) => ReactNode;
  isEmpty?: (data: T) => boolean;
  skeleton?: SkeletonKind;
  /** Custom empty state (default: "Nothing here yet."). */
  empty?: ReactNode;
}) {
  const { t } = useTranslation();
  if (query.isPending) {
    return <LoadingSkeleton kind={skeleton} />;
  }
  if (query.isError) {
    return <ErrorCard message={query.error.message} onRetry={() => void query.refetch()} />;
  }
  if (isEmpty?.(query.data)) {
    return <>{empty ?? <EmptyState title={t('common.empty')} compact />}</>;
  }
  return <>{children(query.data)}</>;
}
