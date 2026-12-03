import { Badge, Tooltip } from '@mantine/core';
import { IconAlertTriangle } from '@tabler/icons-react';
import { useTranslation } from 'react-i18next';
import type { BookingStatus } from '../api/types';
import { attentionReason } from '../lib/bookings';

const statusColors: Record<BookingStatus, string> = {
  Confirmed: 'blue',
  OnTheWay: 'cyan',
  Arrived: 'teal',
  ServiceStarted: 'indigo',
  Completed: 'green',
  Cancelled: 'gray',
  CustomerUnavailable: 'red',
};

export function BookingStatusBadge({ status }: { status: BookingStatus }) {
  const { t } = useTranslation();
  return (
    <Badge color={statusColors[status]} variant="light">
      {t(`bookingStatus.${status}`)}
    </Badge>
  );
}

/** Shown on bookings whose employee became unavailable and nobody else could take the job. */
export function AttentionBadge({ reason }: { reason: string | null }) {
  const { t } = useTranslation();
  return (
    <Tooltip label={attentionReason(reason)} disabled={!reason}>
      <Badge color="orange" variant="filled" leftSection={<IconAlertTriangle size={12} />}>
        {t('bookings.needsAttention')}
      </Badge>
    </Tooltip>
  );
}
