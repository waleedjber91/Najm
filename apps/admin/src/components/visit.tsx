import {
  Alert,
  Anchor,
  Badge,
  Button,
  Card,
  Group,
  Image,
  Modal,
  NumberInput,
  SimpleGrid,
  Stack,
  Table,
  Text,
  Textarea,
  Timeline,
  Title,
} from '@mantine/core';
import { IconCash, IconMapPin, IconPhoto, IconReceipt } from '@tabler/icons-react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { api } from '../api/client';
import type { AdminBooking, BookingPhoto, CashPage, CashPayment } from '../api/types';
import { apiBaseUrl } from '../config/brand';
import { notifyError, notifySaved } from '../lib/feedback';
import { formatDateTime, formatMoney, formatTime } from '../lib/format';

/** Timestamps of the visit and the arrival GPS check. */
export function VisitCard({ booking }: { booking: AdminBooking }) {
  const { t } = useTranslation();
  const b = booking.booking;
  const steps = [
    { label: t('bookingStatus.OnTheWay'), at: b.onTheWayAt },
    { label: t('bookingStatus.Arrived'), at: b.arrivedAt },
    { label: t('bookingStatus.ServiceStarted'), at: b.serviceStartedAt },
    { label: t('bookingStatus.Completed'), at: b.completedAt },
  ];
  const done = steps.filter((s) => s.at).length;
  const arrival = booking.arrival;

  return (
    <Card withBorder>
      <Title order={5} mb="sm">
        {t('visit.title')}
      </Title>
      <Timeline active={done - 1} bulletSize={14} lineWidth={2}>
        {steps.map((s) => (
          <Timeline.Item key={s.label} title={s.label}>
            <Text size="xs" c="dimmed">
              {s.at ? formatTime(s.at) : '—'}
            </Text>
          </Timeline.Item>
        ))}
      </Timeline>
      {arrival && (
        <Stack gap={4} mt="md">
          <Text size="sm" fw={600}>
            {t('visit.arrivalCheck')}
          </Text>
          {arrival.overridden ? (
            <Alert color="orange" p="xs">
              <Text size="sm">
                {t('visit.overridden')}: {arrival.overrideReason}
              </Text>
            </Alert>
          ) : (
            <Group gap="xs">
              <Badge color="green" variant="light">
                {t('visit.gpsOk')}
              </Badge>
              <Text size="sm">
                {t('visit.distance', { meters: Math.round(arrival.distanceMeters ?? 0), accuracy: Math.round(arrival.accuracyMeters ?? 0) })}
              </Text>
              {arrival.latitude != null && (
                <Anchor size="sm" href={`https://www.google.com/maps?q=${arrival.latitude},${arrival.longitude}`} target="_blank" rel="noreferrer">
                  <IconMapPin size={14} />
                </Anchor>
              )}
            </Group>
          )}
        </Stack>
      )}
    </Card>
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
    <Card withBorder>
      <Title order={5} mb="sm">
        {t('visit.photos')}
      </Title>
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
    </Card>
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
    <Card withBorder>
      <Group justify="space-between" mb="sm">
        <Title order={5}>{t('payments.title')}</Title>
        <Group gap="xs">
          <Badge color={b.paymentStatus === 'Paid' ? 'green' : 'gray'} variant="light">
            {t(`bookings.payment.${b.paymentStatus}`)}
          </Badge>
          {canRecord && (
            <Button size="compact-sm" variant="light" leftSection={<IconCash size={14} />} onClick={() => setRecording(true)}>
              {t('payments.record')}
            </Button>
          )}
        </Group>
      </Group>
      {(payments.data?.items.length ?? 0) === 0 ? (
        <Text size="sm" c="dimmed">
          {t('payments.none')}
        </Text>
      ) : (
        <Table>
          <Table.Tbody>
            {payments.data!.items.map((p) => (
              <Table.Tr key={p.id} c={p.status === 'Voided' ? 'dimmed' : undefined}>
                <Table.Td>
                  <Group gap={4}>
                    <IconReceipt size={14} />
                    <Text size="sm" ff="monospace">
                      {p.receiptNumber}
                    </Text>
                  </Group>
                </Table.Td>
                <Table.Td>{formatDateTime(p.collectedAt)}</Table.Td>
                <Table.Td>
                  {p.recordedBy === 'Admin' ? `${t('bookings.actors.Admin')}: ${p.note ?? ''}` : (p.employee?.name ?? '')}
                </Table.Td>
                <Table.Td td={p.status === 'Voided' ? 'line-through' : undefined}>
                  {formatMoney(p.amount)} {p.currency}
                </Table.Td>
                <Table.Td>
                  {p.status === 'Voided' ? (
                    <Text size="xs" c="red">
                      {t('payments.voided')}: {p.voidReason}
                    </Text>
                  ) : (
                    <Button size="compact-xs" color="red" variant="subtle" onClick={() => setVoiding(p)}>
                      {t('payments.void')}
                    </Button>
                  )}
                </Table.Td>
              </Table.Tr>
            ))}
          </Table.Tbody>
        </Table>
      )}
      {voiding && <VoidModal payment={voiding} onClose={() => setVoiding(null)} onDone={refresh} />}
      {recording && <RecordModal booking={booking} onClose={() => setRecording(false)} onDone={refresh} />}
    </Card>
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
