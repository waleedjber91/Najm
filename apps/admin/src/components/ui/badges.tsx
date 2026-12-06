import { Badge, Tooltip, type BadgeProps } from '@mantine/core';
import { useTranslation } from 'react-i18next';
import type { BookingStatus } from '../../api/types';
import { attentionReason } from '../../lib/bookings';
import { activeStatus, attention, bookingStatus, paymentStatus, type PaymentStatus } from '../../theme/status';

type Size = BadgeProps['size'];

export function StatusBadge({ active, size }: { active: boolean; size?: Size }) {
  const { t } = useTranslation();
  const style = active ? activeStatus.active : activeStatus.inactive;
  return (
    <Badge color={style.color} size={size} leftSection={<Dot />}>
      {t(style.labelKey)}
    </Badge>
  );
}

function Dot() {
  return <span aria-hidden style={{ width: 6, height: 6, borderRadius: 6, background: 'currentColor', display: 'inline-block' }} />;
}

/** A booking status in its colour with its icon (see theme/status.ts). */
export function BookingStatusBadge({ status, size }: { status: BookingStatus; size?: Size }) {
  const { t } = useTranslation();
  const style = bookingStatus[status];
  const Icon = style.icon;
  return (
    <Badge color={style.color} size={size} leftSection={<Icon size={12} stroke={2} />}>
      {t(style.labelKey)}
    </Badge>
  );
}

export function PaymentBadge({ status, size }: { status: PaymentStatus; size?: Size }) {
  const { t } = useTranslation();
  const style = paymentStatus[status];
  const Icon = style.icon;
  return (
    <Badge color={style.color} size={size} variant="outline" leftSection={<Icon size={12} stroke={2} />}>
      {t(style.labelKey)}
    </Badge>
  );
}

/** Shown on bookings whose employee became unavailable and nobody else could take the job. */
export function AttentionBadge({ reason, size }: { reason: string | null; size?: Size }) {
  const { t } = useTranslation();
  const Icon = attention.icon;
  return (
    <Tooltip label={attentionReason(reason)} disabled={!reason}>
      <Badge color={attention.color} variant="filled" size={size} leftSection={<Icon size={12} />}>
        {t(attention.labelKey)}
      </Badge>
    </Tooltip>
  );
}
