import { Text } from '@mantine/core';
import { modals } from '@mantine/modals';
import { notifications } from '@mantine/notifications';
import type { WithImpact } from '../api/types';
import i18n from '../i18n';

export function notifyError(error: unknown) {
  notifications.show({
    color: 'red',
    message: error instanceof Error ? error.message : String(error),
  });
}

export function notifySaved(message?: string) {
  notifications.show({ color: 'green', message: message ?? i18n.t('common.saved') });
}

/** Reports what a roster change did to booked jobs: moved to other employees and/or flagged for attention. */
export function notifyImpact(impact: WithImpact | null | undefined) {
  if (!impact || impact.affectedReservations === 0) {
    return;
  }
  if (impact.reassigned > 0) {
    notifications.show({ color: 'blue', message: i18n.t('employees.reassigned', { count: impact.reassigned }) });
  }
  if (impact.needsAttention > 0) {
    notifications.show({ color: 'orange', autoClose: false, message: i18n.t('employees.needsAttention', { count: impact.needsAttention }) });
  }
}

export function confirmAction(message: string, onConfirm: () => void, danger = true) {
  modals.openConfirmModal({
    title: i18n.t('common.confirmTitle'),
    children: <Text size="sm">{message}</Text>,
    labels: { confirm: i18n.t('common.save'), cancel: i18n.t('common.cancel') },
    confirmProps: danger ? { color: 'red' } : undefined,
    onConfirm,
  });
}
