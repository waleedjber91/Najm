import {
  Alert,
  Anchor,
  Badge,
  Button,
  Card,
  Group,
  Modal,
  Rating,
  SimpleGrid,
  Stack,
  Table,
  Text,
  Textarea,
  Timeline,
  Title,
  Select,
} from '@mantine/core';
import { DatePickerInput, TimeInput } from '@mantine/dates';
import { IconAlertTriangle, IconCalendarTime, IconMapPin, IconMapPinCheck, IconUserCheck, IconX } from '@tabler/icons-react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useState, type ReactNode } from 'react';
import { useTranslation } from 'react-i18next';
import { Link, useParams } from 'react-router';
import { api } from '../api/client';
import type { AdminBooking, Employee } from '../api/types';
import { BookingStatusBadge } from '../components/bookings';
import { attentionReason } from '../lib/bookings';
import { QueryState } from '../components/common';
import { PaymentCard, PhotosCard, VisitCard } from '../components/visit';
import { notifyError, notifySaved } from '../lib/feedback';
import { businessIso, businessToday, formatDateTime, formatMoney, formatTime, inBusinessTime } from '../lib/format';

type Action = 'assign' | 'reschedule' | 'cancel' | 'arrival' | null;

export function BookingDetailPage() {
  const { id = '' } = useParams();
  const { t } = useTranslation();
  const key = ['/admin/bookings', id];
  const booking = useQuery({ queryKey: key, queryFn: () => api.get<AdminBooking>(`/admin/bookings/${id}`) });
  const [action, setAction] = useState<Action>(null);

  return (
    <>
      <Anchor component={Link} to="/bookings" size="sm">
        ← {t('bookings.back')}
      </Anchor>
      <QueryState query={booking}>
        {(data) => {
          const b = data.booking;
          const editable = b.status === 'Confirmed';
          const cancellable = ['Confirmed', 'OnTheWay', 'Arrived'].includes(b.status);
          const canOverrideArrival = ['Confirmed', 'OnTheWay'].includes(b.status) && !data.needsAttention;
          return (
            <Stack mt="sm">
              <Group justify="space-between">
                <Group>
                  <Title order={2} ff="monospace">
                    {b.reference}
                  </Title>
                  <BookingStatusBadge status={b.status} />
                  <Badge variant="outline" color={b.paymentStatus === 'Paid' ? 'green' : 'gray'}>
                    {t(`bookings.payment.${b.paymentStatus}`)}
                  </Badge>
                </Group>
                <Group>
                  {editable && (
                    <>
                      <Button variant="default" leftSection={<IconUserCheck size={16} />} onClick={() => setAction('assign')}>
                        {data.employee ? t('bookings.reassign') : t('bookings.assign')}
                      </Button>
                      <Button variant="default" leftSection={<IconCalendarTime size={16} />} onClick={() => setAction('reschedule')}>
                        {t('bookings.reschedule')}
                      </Button>
                    </>
                  )}
                  {canOverrideArrival && (
                    <Button variant="default" leftSection={<IconMapPinCheck size={16} />} onClick={() => setAction('arrival')}>
                      {t('visit.confirmArrival')}
                    </Button>
                  )}
                  {cancellable && (
                    <Button color="red" variant="light" leftSection={<IconX size={16} />} onClick={() => setAction('cancel')}>
                      {t('bookings.cancel')}
                    </Button>
                  )}
                </Group>
              </Group>

              {data.needsAttention && (
                <Alert color="orange" icon={<IconAlertTriangle />} title={t('bookings.needsAttention')}>
                  {t('bookings.attentionHelp', { reason: attentionReason(data.attentionReason) })}
                </Alert>
              )}
              {b.status === 'Cancelled' && (
                <Alert color="gray" title={t('bookings.cancelledAt', { at: b.cancelledAt ? formatDateTime(b.cancelledAt) : '' })}>
                  {data.cancellationReason ?? '—'}
                </Alert>
              )}

              <SimpleGrid cols={{ base: 1, md: 3 }}>
                <Section title={t('bookings.schedule')}>
                  <Field label={t('bookings.when')}>
                    {formatDateTime(b.startsAt)} – {formatTime(b.endsAt)}
                  </Field>
                  <Field label={t('bookings.duration')}>
                    {b.durationMinutes} {t('common.minutes')}
                  </Field>
                  <Field label={t('bookings.employee')}>
                    {data.employee ? (
                      <Anchor component={Link} to={`/employees/${data.employee.id}`}>
                        {data.employee.name} ({data.employee.code})
                      </Anchor>
                    ) : (
                      <Text c="orange">{t('bookings.unassigned')}</Text>
                    )}
                  </Field>
                  <Field label={t('bookings.changeDeadline')}>
                    {formatDateTime(b.changeDeadline)} {b.canChange ? '' : `(${t('bookings.passed')})`}
                  </Field>
                </Section>

                <Section title={t('bookings.customer')}>
                  <Field label={t('common.name')}>
                    <Anchor component={Link} to={`/customers/${data.customer.id}`}>
                      {data.customer.name ?? '—'}
                    </Anchor>
                  </Field>
                  <Field label={t('employees.mobile')}>
                    <span dir="ltr">{data.customer.mobile}</span>
                  </Field>
                  <Field label={t('bookings.vehicle')}>
                    <span dir="ltr" style={{ fontFamily: 'monospace' }}>
                      {b.vehicle.plateNumber}
                    </span>{' '}
                    · {b.vehicle.make} {b.vehicle.model} {b.vehicle.year} · {b.vehicle.color} · {b.vehicle.category}
                  </Field>
                  {b.notes && <Field label={t('employees.notes')}>{b.notes}</Field>}
                </Section>

                <Section title={t('bookings.location')}>
                  <Field label={t('bookings.area')}>{b.location.serviceArea}</Field>
                  {b.location.label && <Field label={t('bookings.address')}>{b.location.label}</Field>}
                  <Text size="sm">
                    {[b.location.street, b.location.buildingNumber, b.location.floor, b.location.apartment].filter(Boolean).join(' · ')}
                  </Text>
                  {b.location.landmark && <Field label={t('bookings.landmark')}>{b.location.landmark}</Field>}
                  {b.location.accessInstructions && <Field label={t('bookings.access')}>{b.location.accessInstructions}</Field>}
                  {b.location.gateCode && <Field label={t('bookings.gateCode')}>{b.location.gateCode}</Field>}
                  {b.location.parkingDetails && <Field label={t('bookings.parking')}>{b.location.parkingDetails}</Field>}
                  {b.location.notes && <Field label={t('employees.notes')}>{b.location.notes}</Field>}
                  <Anchor
                    size="sm"
                    href={`https://www.google.com/maps?q=${b.location.latitude},${b.location.longitude}`}
                    target="_blank"
                    rel="noreferrer"
                  >
                    <Group gap={4}>
                      <IconMapPin size={14} />
                      {t('bookings.openMap')}
                    </Group>
                  </Anchor>
                </Section>
              </SimpleGrid>

              {b.status !== 'Confirmed' && b.status !== 'Cancelled' && (
                <SimpleGrid cols={{ base: 1, md: 2 }}>
                  <VisitCard booking={data} />
                  <PhotosCard photos={data.photos} />
                </SimpleGrid>
              )}

              <PaymentCard booking={data} />

              <Section title={t('bookings.services')}>
                <Table>
                  <Table.Tbody>
                    {b.lines.map((line) => (
                      <Table.Tr key={`${line.kind}-${line.itemId}`}>
                        <Table.Td>
                          {line.name}{' '}
                          {line.kind === 'Extra' && (
                            <Badge size="xs" variant="light">
                              {t('availability.extras')}
                            </Badge>
                          )}
                        </Table.Td>
                        <Table.Td>
                          {line.durationMinutes} {t('common.minutes')}
                        </Table.Td>
                        <Table.Td ta="end">{formatMoney(line.price)}</Table.Td>
                      </Table.Tr>
                    ))}
                    {b.discount > 0 && (
                      <>
                        <Table.Tr>
                          <Table.Td>{t('bookings.subtotal')}</Table.Td>
                          <Table.Td />
                          <Table.Td ta="end">{formatMoney(b.subtotal)}</Table.Td>
                        </Table.Tr>
                        <Table.Tr>
                          <Table.Td>
                            {t('bookings.discount')}{' '}
                            {b.couponCode && (
                              <Badge size="xs" variant="light" color="green" ff="monospace">
                                {b.couponCode}
                              </Badge>
                            )}
                          </Table.Td>
                          <Table.Td />
                          <Table.Td ta="end" c="green">
                            −{formatMoney(b.discount)}
                          </Table.Td>
                        </Table.Tr>
                      </>
                    )}
                    <Table.Tr>
                      <Table.Td fw={700}>{t('bookings.total')}</Table.Td>
                      <Table.Td />
                      <Table.Td ta="end" fw={700}>
                        {formatMoney(b.totalPrice)} {t('common.jod')}
                      </Table.Td>
                    </Table.Tr>
                  </Table.Tbody>
                </Table>
              </Section>

              {b.status === 'Completed' && (
                <Section title={t('bookings.rating')}>
                  {data.rating ? (
                    <Stack gap={4}>
                      <Group gap="xs">
                        <Rating value={data.rating.score} readOnly />
                        <Text size="xs" c="dimmed">
                          {formatDateTime(data.rating.createdAt)}
                        </Text>
                      </Group>
                      {data.rating.comment && <Text size="sm">{data.rating.comment}</Text>}
                    </Stack>
                  ) : (
                    <Text size="sm" c="dimmed">
                      {t('bookings.notRated')}
                    </Text>
                  )}
                </Section>
              )}

              <SimpleGrid cols={{ base: 1, md: 2 }}>
                <Section title={t('bookings.statusHistory')}>
                  <Timeline bulletSize={14} lineWidth={2} active={data.statusHistory.length}>
                    {data.statusHistory.map((c, i) => (
                      <Timeline.Item key={i} title={<BookingStatusBadge status={c.to} />}>
                        <Text size="xs" c="dimmed">
                          {formatDateTime(c.at)} · {t(`bookings.actors.${c.actorRole}`)}
                        </Text>
                        {c.reason && <Text size="sm">{c.reason}</Text>}
                      </Timeline.Item>
                    ))}
                  </Timeline>
                </Section>
                <Section title={t('bookings.assignmentHistory')}>
                  <Timeline bulletSize={14} lineWidth={2} active={data.assignmentHistory.length}>
                    {data.assignmentHistory.map((c, i) => (
                      <Timeline.Item key={i} title={t(`bookings.kinds.${c.kind}`)} color={c.kind === 'Flagged' ? 'orange' : undefined}>
                        <Text size="xs" c="dimmed">
                          {formatDateTime(c.at)} · {t(`bookings.actors.${c.actorRole}`)}
                        </Text>
                        {(c.fromEmployee || c.toEmployee) && c.fromEmployee?.id !== c.toEmployee?.id && (
                          <Text size="sm">
                            {c.fromEmployee?.name ?? '—'} → {c.toEmployee?.name ?? '—'}
                          </Text>
                        )}
                        {c.fromStartsAt && c.toStartsAt && c.fromStartsAt !== c.toStartsAt && (
                          <Text size="sm">
                            {formatDateTime(c.fromStartsAt)} → {formatDateTime(c.toStartsAt)}
                          </Text>
                        )}
                        {c.reason && (
                          <Text size="sm" c="dimmed">
                            {attentionReason(c.reason)}
                          </Text>
                        )}
                      </Timeline.Item>
                    ))}
                  </Timeline>
                </Section>
              </SimpleGrid>

              {action === 'assign' && <AssignModal booking={data} onClose={() => setAction(null)} />}
              {action === 'reschedule' && <RescheduleModal booking={data} onClose={() => setAction(null)} />}
              {action === 'cancel' && <CancelModal booking={data} onClose={() => setAction(null)} />}
              {action === 'arrival' && <ArrivalModal booking={data} onClose={() => setAction(null)} />}
            </Stack>
          );
        }}
      </QueryState>
    </>
  );
}

function Section({ title, children }: { title: string; children: ReactNode }) {
  return (
    <Card withBorder>
      <Title order={5} mb="sm">
        {title}
      </Title>
      <Stack gap={6}>{children}</Stack>
    </Card>
  );
}

function Field({ label, children }: { label: string; children: ReactNode }) {
  return (
    <div>
      <Text size="xs" c="dimmed">
        {label}
      </Text>
      <Text size="sm" component="div">
        {children}
      </Text>
    </div>
  );
}

/** Shared by the action modals: posts, refreshes the booking (and lists), and closes. */
function useBookingAction(booking: AdminBooking, path: string, onClose: () => void) {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: (body: unknown) => api.post<AdminBooking>(`/admin/bookings/${booking.booking.id}/${path}`, body),
    onSuccess: async (updated) => {
      queryClient.setQueryData(['/admin/bookings', booking.booking.id], updated);
      await queryClient.invalidateQueries({ queryKey: ['/admin/bookings'], refetchType: 'none' });
      await queryClient.invalidateQueries({ queryKey: ['/admin/bookings/summary'] });
      notifySaved();
      onClose();
    },
    onError: notifyError,
  });
}

function AssignModal({ booking, onClose }: { booking: AdminBooking; onClose: () => void }) {
  const { t } = useTranslation();
  const employees = useQuery({ queryKey: ['/admin/employees'], queryFn: () => api.get<Employee[]>('/admin/employees') });
  const [employeeId, setEmployeeId] = useState<string | null>('auto');
  const [reason, setReason] = useState('');
  const assign = useBookingAction(booking, 'assign', onClose);

  return (
    <Modal opened onClose={onClose} title={t('bookings.assignTitle')}>
      <Stack>
        <Text size="sm" c="dimmed">
          {t('bookings.assignHint')}
        </Text>
        <Select
          label={t('bookings.employee')}
          data={[
            { value: 'auto', label: t('bookings.automatic') },
            ...(employees.data ?? [])
              .filter((e) => e.isActive)
              .map((e) => ({
                value: e.id,
                label: `${e.fullName} (${e.employeeCode})${e.id === booking.employee?.id ? ` · ${t('bookings.current')}` : ''}`,
              })),
          ]}
          value={employeeId}
          onChange={setEmployeeId}
          searchable
          allowDeselect={false}
        />
        <Textarea label={t('employees.reason')} value={reason} onChange={(e) => setReason(e.currentTarget.value)} maxLength={300} />
        <Group justify="flex-end">
          <Button variant="default" onClick={onClose}>
            {t('common.cancel')}
          </Button>
          <Button
            loading={assign.isPending}
            onClick={() => assign.mutate({ employeeId: employeeId === 'auto' ? null : employeeId, reason: reason || null })}
          >
            {t('common.save')}
          </Button>
        </Group>
      </Stack>
    </Modal>
  );
}

function RescheduleModal({ booking, onClose }: { booking: AdminBooking; onClose: () => void }) {
  const { t } = useTranslation();
  const current = inBusinessTime(booking.booking.startsAt);
  const [date, setDate] = useState<string | null>(current.format('YYYY-MM-DD'));
  const [time, setTime] = useState(current.format('HH:mm'));
  const [reason, setReason] = useState('');
  const reschedule = useBookingAction(booking, 'reschedule', onClose);

  return (
    <Modal opened onClose={onClose} title={t('bookings.rescheduleTitle')}>
      <Stack>
        <Text size="sm" c="dimmed">
          {t('bookings.rescheduleHint')}
        </Text>
        <Group grow>
          <DatePickerInput label={t('common.date')} value={date} onChange={setDate} minDate={businessToday()} />
          <TimeInput label={t('common.time')} value={time} onChange={(e) => setTime(e.currentTarget.value)} />
        </Group>
        <Textarea label={t('employees.reason')} value={reason} onChange={(e) => setReason(e.currentTarget.value)} maxLength={300} />
        <Group justify="flex-end">
          <Button variant="default" onClick={onClose}>
            {t('common.cancel')}
          </Button>
          <Button
            loading={reschedule.isPending}
            disabled={!date || !time}
            onClick={() => reschedule.mutate({ startsAt: businessIso(date!, time), reason: reason || null })}
          >
            {t('common.save')}
          </Button>
        </Group>
      </Stack>
    </Modal>
  );
}

function CancelModal({ booking, onClose }: { booking: AdminBooking; onClose: () => void }) {
  const { t } = useTranslation();
  const [reason, setReason] = useState('');
  const cancel = useBookingAction(booking, 'cancel', onClose);

  return (
    <Modal opened onClose={onClose} title={t('bookings.cancelTitle', { reference: booking.booking.reference })}>
      <Stack>
        <Text size="sm">{t('bookings.cancelHint')}</Text>
        <Textarea
          label={t('employees.reason')}
          value={reason}
          onChange={(e) => setReason(e.currentTarget.value)}
          maxLength={300}
          required
        />
        <Group justify="flex-end">
          <Button variant="default" onClick={onClose}>
            {t('common.cancel')}
          </Button>
          <Button color="red" loading={cancel.isPending} disabled={!reason.trim()} onClick={() => cancel.mutate({ reason: reason.trim() })}>
            {t('bookings.confirmCancel')}
          </Button>
        </Group>
      </Stack>
    </Modal>
  );
}

function ArrivalModal({ booking, onClose }: { booking: AdminBooking; onClose: () => void }) {
  const { t } = useTranslation();
  const [reason, setReason] = useState('');
  const confirm = useBookingAction(booking, 'arrival-override', onClose);

  return (
    <Modal opened onClose={onClose} title={t('visit.confirmArrival')}>
      <Stack>
        <Text size="sm">{t('visit.confirmArrivalHint')}</Text>
        <Textarea label={t('employees.reason')} value={reason} onChange={(e) => setReason(e.currentTarget.value)} maxLength={300} required />
        <Group justify="flex-end">
          <Button variant="default" onClick={onClose}>
            {t('common.cancel')}
          </Button>
          <Button disabled={!reason.trim()} loading={confirm.isPending} onClick={() => confirm.mutate({ reason: reason.trim() })}>
            {t('visit.confirmArrival')}
          </Button>
        </Group>
      </Stack>
    </Modal>
  );
}
