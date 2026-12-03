import { Text } from '@mantine/core';
import { modals } from '@mantine/modals';
import { notifications } from '@mantine/notifications';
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

/** Warns when a roster change leaves reserved jobs without a fitting employee. */
export function notifyImpact(affectedReservations: number) {
  if (affectedReservations > 0) {
    notifications.show({
      color: 'orange',
      autoClose: false,
      message: i18n.t('employees.affected', { count: affectedReservations }),
    });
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
