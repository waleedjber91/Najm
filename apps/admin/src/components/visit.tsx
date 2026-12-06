import {
  Alert,
  Anchor,
  Badge,
  Button,
  Group,
  Image,
  Modal,
  NumberInput,
  SimpleGrid,
  Stack,
  Text,
  Textarea,
} from '@mantine/core';
import { IconCash, IconMapPin, IconPhoto, IconReceipt } from '@tabler/icons-react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { api } from '../api/client';
import type { AdminBooking, BookingPhoto, CashPage, CashPayment } from '../api/types';
import { apiBaseUrl } from '../config/brand';
import { notifyError, notifySaved } from '../lib/feedback';
import { formatDateTime, formatMoney } from '../lib/format';
import { PaymentBadge, SectionCard } from './ui';

/** The arrival GPS check (or the operations override). The visit's step times are in the booking's progress tracker. */
export function VisitCard({ booking }: { booking: AdminBooking }) {
  const { t } = useTranslation();
  const arrival = booking.arrival;
  if (!arrival) return null;

  return (
    <SectionCard title={t('visit.arrivalCheck')} icon={<IconMapPin size={18} />}>
      {arrival.overridden ? (
        <Alert color="orange" p="xs">
          <Text size="sm">
            {t('visit.overridden')}: {arrival.overrideReason}
          </Text>
        </Alert>
      ) : (
        <Stack gap="xs" align="flex-start">
          <Badge color="green" variant="light" size="lg">
            {t('visit.gpsOk')}
          </Badge>
          <Text size="sm">
            {t('visit.distance', { meters: Math.round(arrival.distanceMeters ?? 0), accuracy: Math.round(arrival.accuracyMeters ?? 0) })}
          </Text>
          {arrival.latitude != null && (
            <Anchor size="sm" href={`https://www.google.com/maps?q=${arrival.latitude},${arrival.longitude}`} target="_blank" rel="noreferrer">
              <Group gap={4}>
                <IconMapPin size={14} aria-hidden />
                {t('bookings.openMap')}
              </Group>
            </Anchor>
          )}
        </Stack>
      )}
    </SectionCard>
  );
}

/** Before/after evidence; click a photo to enlarge it. */
export function PhotosCard({ photos }: { photos: BookingPhoto[] }) {
  const { t } = useTranslation();
  const [open, setOpen] = useState<BookingPhoto | null>(null);
  const groups: { kind: BookingPhoto['kind']; title: string }[] = [
    { kind: 'Before', title: t('visit.before') },
    { kind: 'After', title: t('visit.after') },
  ];

  return (
    <SectionCard title={t('visit.photos')} icon={<IconPhoto size={18} />}>
      {photos.length === 0 ? (
        <Group gap="xs" c="dimmed">
          <IconPhoto size={18} />
          <Text size="sm">{t('visit.noPhotos')}</Text>
        </Group>
      ) : (
        <Stack>
          {groups.map((g) => {
            const list = photos.filter((p) => p.kind === g.kind);
            return (
              <div key={g.kind}>
                <Text size="sm" fw={600} mb={6}>
                  {g.title} ({list.length})
                </Text>
                <SimpleGrid cols={{ base: 3, sm: 4, lg: 6 }} spacing="xs">
                  {list.map((p) => (
                    <Image
                      key={p.id}
                      src={apiBaseUrl + p.url}
                      h={90}
                      radius="sm"
                      fit="cover"
                      style={{ cursor: 'zoom-in' }}
                      onClick={() => setOpen(p)}
                      alt={g.title}
                    />
                  ))}
                </SimpleGrid>
              </div>
            );
          })}
        </Stack>
      )}
      <Modal opened={!!open} onClose={() => setOpen(null)} size="xl" title={open ? (open.kind === 'Before' ? t('visit.before') : t('visit.after')) : ''}>
        {open && (
          <Stack gap="xs">
            <Image src={apiBaseUrl + open.url} radius="sm" alt="" />
            <Text size="sm" c="dimmed">
              {t('visit.captured', { at: formatDateTime(open.capturedAt) })}
              {open.distanceMeters != null && ` · ${t('visit.fromPin', { meters: Math.round(open.distanceMeters) })}`}
            </Text>
          </Stack>
        )}
      </Modal>
    </SectionCard>
  );
}

/** Cash records of the booking, with void and record-on-behalf actions. */
export function PaymentCard({ booking }: { booking: AdminBooking }) {
  const { t } = useTranslation();
  const queryClient = useQueryClient();
  const b = booking.booking;
  const url = `/admin/payments/cash?bookingId=${b.id}`;
  const payments = useQuery({ queryKey: ['/admin/payments/cash', url], queryFn: () => api.get<CashPage>(url) });
  const [voiding, setVoiding] = useState<CashPayment | null>(null);
  const [recording, setRecording] = useState(false);
  const canRecord = b.paymentStatus === 'Unpaid' && ['Arrived', 'ServiceStarted', 'Completed'].includes(b.status);

  const refresh = async () => {
    await queryClient.invalidateQueries({ queryKey: ['/admin/payments/cash'] });
    await queryClient.invalidateQueries({ queryKey: ['/admin/bookings', b.id] });
  };

  return (
    <SectionCard
      title={t('payments.title')}
      icon={<IconCash size={18} />}
      actions={
        <>
          <PaymentBadge status={b.paymentStatus} />
          {canRecord && (
            <Button size="compact-sm" variant="light" leftSection={<IconCash size={14} />} onClick={() => setRecording(true)}>
              {t('payments.record')}
            </Button>
          )}
        </>
      }
    >
      {(payments.data?.items.length ?? 0) === 0 ? (
        <Text size="sm" c="dimmed">
          {t('payments.none')}
        </Text>
      ) : (
        <Stack gap="xs">
          {payments.data!.items.map((p) => {
            const voided = p.status === 'Voided';
            return (
              <Stack
                key={p.id}
                gap={2}
                p="sm"
                style={{ border: '1px solid var(--app-border)', borderRadius: 'var(--mantine-radius-md)', opacity: voided ? 0.75 : 1 }}
              >
                <Group justify="space-between" wrap="nowrap">
                  <Group gap={6} wrap="nowrap">
                    <IconReceipt size={16} aria-hidden />
                    <Text size="sm" ff="var(--app-mono)" fw={600} dir="ltr">
                      {p.receiptNumber}
                    </Text>
                  </Group>
                  <Text size="sm" fw={700} td={voided ? 'line-through' : undefined} className="tabular" style={{ whiteSpace: 'nowrap' }}>
                    {formatMoney(p.amount)} {p.currency}
                  </Text>
                </Group>
                <Text size="xs" c="dimmed">
                  {formatDateTime(p.collectedAt)} ·{' '}
                  {p.recordedBy === 'Admin' ? `${t('bookings.actors.Admin')}: ${p.note ?? ''}` : (p.employee?.name ?? '')}
                </Text>
                {voided ? (
                  <Text size="xs" c="red">
                    {t('payments.voided')}: {p.voidReason}
                  </Text>
                ) : (
                  <Group justify="flex-end">
                    <Button size="compact-xs" color="red" variant="subtle" onClick={() => setVoiding(p)}>
                      {t('payments.void')}
                    </Button>
                  </Group>
                )}
              </Stack>
            );
          })}
        </Stack>
      )}
      {voiding && <VoidModal payment={voiding} onClose={() => setVoiding(null)} onDone={refresh} />}
      {recording && <RecordModal booking={booking} onClose={() => setRecording(false)} onDone={refresh} />}
    </SectionCard>
  );
}

export function VoidModal({ payment, onClose, onDone }: { payment: CashPayment; onClose: () => void; onDone: () => Promise<void> }) {
  const { t } = useTranslation();
  const [reason, setReason] = useState('');
  const mutation = useMutation({
    mutationFn: () => api.post(`/admin/payments/${payment.id}/void`, { reason: reason.trim() }),
    onSuccess: async () => {
      await onDone();
      notifySaved();
      onClose();
    },
    onError: notifyError,
  });
  return (
    <Modal opened onClose={onClose} title={t('payments.voidTitle', { receipt: payment.receiptNumber })}>
      <Stack>
        <Text size="sm">{t('payments.voidHint')}</Text>
        <Textarea label={t('employees.reason')} required value={reason} onChange={(e) => setReason(e.currentTarget.value)} maxLength={300} />
        <Group justify="flex-end">
          <Button variant="default" onClick={onClose}>
            {t('common.cancel')}
          </Button>
          <Button color="red" disabled={!reason.trim()} loading={mutation.isPending} onClick={() => mutation.mutate()}>
            {t('payments.void')}
          </Button>
        </Group>
      </Stack>
    </Modal>
  );
}

function RecordModal({ booking, onClose, onDone }: { booking: AdminBooking; onClose: () => void; onDone: () => Promise<void> }) {
  const { t } = useTranslation();
  const [amount, setAmount] = useState<number | string>(booking.booking.totalPrice);
  const [reason, setReason] = useState('');
  const mutation = useMutation({
    mutationFn: () => api.post(`/admin/bookings/${booking.booking.id}/cash-payment`, { amount: Number(amount), reason: reason.trim() }),
    onSuccess: async () => {
      await onDone();
      notifySaved();
      onClose();
    },
    onError: notifyError,
  });
  return (
    <Modal opened onClose={onClose} title={t('payments.recordTitle')}>
      <Stack>
        <Text size="sm" c="dimmed">
          {t('payments.recordHint', { employee: booking.employee?.name ?? '—' })}
        </Text>
        <NumberInput label={`${t('payments.amount')} (${t('common.jod')})`} value={amount} onChange={setAmount} decimalScale={3} fixedDecimalScale min={0} />
        <Textarea label={t('employees.reason')} required value={reason} onChange={(e) => setReason(e.currentTarget.value)} maxLength={300} />
        <Group justify="flex-end">
          <Button variant="default" onClick={onClose}>
            {t('common.cancel')}
          </Button>
          <Button disabled={!reason.trim()} loading={mutation.isPending} onClick={() => mutation.mutate()}>
            {t('common.save')}
          </Button>
        </Group>
      </Stack>
    </Modal>
  );
}
