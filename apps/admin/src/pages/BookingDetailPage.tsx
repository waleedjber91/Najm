import {
  Alert,
  Badge,
  Button,
  Grid,
  Group,
  Modal,
  Rating,
  SimpleGrid,
  Stack,
  Stepper,
  Table,
  Text,
  Textarea,
  ThemeIcon,
  Timeline,
  Select,
  useMatches,
} from '@mantine/core';
import { DatePickerInput, TimeInput } from '@mantine/dates';
import {
  IconAlertTriangle,
  IconArrowsExchange,
  IconCalendarTime,
  IconExternalLink,
  IconHistory,
  IconListDetails,
  IconMapPin,
  IconMapPinCheck,
  IconStar,
  IconUser,
  IconUserCheck,
  IconX,
} from '@tabler/icons-react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { useParams } from 'react-router';
import { api } from '../api/client';
import type { AdminBooking, BookingStatus, Employee } from '../api/types';
import { PinMap } from '../components/AreaMap';
import {
  AttentionBadge,
  BookingStatusBadge,
  EntityLink,
  KeyValue,
  Money,
  PageHeader,
  PaymentBadge,
  Plate,
  QueryState,
  Reference,
  SectionCard,
} from '../components/ui';
import { PaymentCard, PhotosCard, VisitCard } from '../components/visit';
import { attentionReason } from '../lib/bookings';
import { notifyError, notifySaved } from '../lib/feedback';
import { businessIso, businessToday, formatDateTime, formatMoney, formatTime, inBusinessTime } from '../lib/format';
import { bookingStatus } from '../theme/status';

type Action = 'assign' | 'reschedule' | 'cancel' | 'arrival' | null;

/** The visit's steps, in order, for the progress tracker. */
const progress: BookingStatus[] = ['Confirmed', 'OnTheWay', 'Arrived', 'ServiceStarted', 'Completed'];

export function BookingDetailPage() {
  const { id = '' } = useParams();
  const { t } = useTranslation();
  const key = ['/admin/bookings', id];
  const booking = useQuery({ queryKey: key, queryFn: () => api.get<AdminBooking>(`/admin/bookings/${id}`) });
  const [action, setAction] = useState<Action>(null);

  return (
    <QueryState query={booking}>
      {(data) => {
        const b = data.booking;
        const editable = b.status === 'Confirmed';
        const cancellable = ['Confirmed', 'OnTheWay', 'Arrived'].includes(b.status);
        const canOverrideArrival = ['Confirmed', 'OnTheWay'].includes(b.status) && !data.needsAttention;
        const visitStarted = b.status !== 'Confirmed' && b.status !== 'Cancelled';
        return (
          <>
            <PageHeader
              breadcrumbs={[{ label: t('nav.bookings'), to: '/bookings' }, { label: b.reference }]}
              title={<Reference value={b.reference} copy fz={26} fw={700} />}
              subtitle={`${formatDateTime(b.startsAt)} – ${formatTime(b.endsAt)} · ${b.location.serviceArea}`}
              badge={
                <Group gap={6}>
                  <BookingStatusBadge status={b.status} size="lg" />
                  <PaymentBadge status={b.paymentStatus} size="lg" />
                  {data.needsAttention && <AttentionBadge reason={data.attentionReason} size="lg" />}
                </Group>
              }
            >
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
            </PageHeader>

            <Stack gap="md">
              {data.needsAttention && (
                <Alert color="orange" variant="light" icon={<IconAlertTriangle />} title={t('bookings.needsAttention')}>
                  {t('bookings.attentionHelp', { reason: attentionReason(data.attentionReason) })}
                </Alert>
              )}
              {b.status === 'Cancelled' && (
                <Alert color="gray" icon={<IconX />} title={t('bookings.cancelledAt', { at: b.cancelledAt ? formatDateTime(b.cancelledAt) : '' })}>
                  {data.cancellationReason ?? '—'}
                </Alert>
              )}

              <ProgressCard booking={data} />

              <Grid gap="md">
                <Grid.Col span={{ base: 12, lg: 8 }}>
                  <Stack gap="md">
                    <SimpleGrid cols={{ base: 1, md: 2 }} spacing="md">
                      <SectionCard title={t('bookings.schedule')} icon={<IconCalendarTime size={18} />}>
                        <KeyValue
                          cols={1}
                          items={[
                            {
                              label: t('bookings.when'),
                              value: `${formatDateTime(b.startsAt)} – ${formatTime(b.endsAt)}`,
                            },
                            { label: t('bookings.duration'), value: `${b.durationMinutes} ${t('common.minutes')}` },
                            {
                              label: t('bookings.employee'),
                              value: data.employee ? (
                                <EntityLink
                                  to={`/employees/${data.employee.id}`}
                                  name={data.employee.name}
                                  sub={data.employee.code}
                                  color="indigo"
                                />
                              ) : (
                                <Text size="sm" c="orange" fw={600}>
                                  {t('bookings.unassigned')}
                                </Text>
                              ),
                            },
                            {
                              label: t('bookings.changeDeadline'),
                              value: (
                                <Group gap={6}>
                                  {formatDateTime(b.changeDeadline)}
                                  {!b.canChange && (
                                    <Badge size="xs" color="gray">
                                      {t('bookings.passed')}
                                    </Badge>
                                  )}
                                </Group>
                              ),
                            },
                          ]}
                        />
                      </SectionCard>

                      <SectionCard title={t('bookings.customer')} icon={<IconUser size={18} />}>
                        <Stack gap="md">
                          <EntityLink to={`/customers/${data.customer.id}`} name={data.customer.name ?? '—'} sub={data.customer.mobile} />
                          <KeyValue
                            cols={1}
                            items={[
                              {
                                label: t('bookings.vehicle'),
                                value: (
                                  <Stack gap={4} align="flex-start">
                                    <Plate value={b.vehicle.plateNumber} />
                                    <Text size="sm">
                                      {b.vehicle.make} {b.vehicle.model} {b.vehicle.year} · {b.vehicle.color}
                                    </Text>
                                    <Text size="xs" c="dimmed">
                                      {b.vehicle.category}
                                    </Text>
                                  </Stack>
                                ),
                              },
                              ...(b.notes ? [{ label: t('employees.notes'), value: b.notes }] : []),
                            ]}
                          />
                        </Stack>
                      </SectionCard>
                    </SimpleGrid>

                    <SectionCard
                      title={t('bookings.location')}
                      icon={<IconMapPin size={18} />}
                      actions={
                        <Button
                          component="a"
                          size="xs"
                          variant="light"
                          href={`https://www.google.com/maps?q=${b.location.latitude},${b.location.longitude}`}
                          target="_blank"
                          rel="noreferrer"
                          rightSection={<IconExternalLink size={14} />}
                        >
                          {t('bookings.openMap')}
                        </Button>
                      }
                    >
                      <SimpleGrid cols={{ base: 1, md: 2 }} spacing="md">
                        <PinMap point={b.location} height={220} />
                        <KeyValue
                          cols={1}
                          items={[
                            { label: t('bookings.area'), value: b.location.serviceArea },
                            ...(b.location.label ? [{ label: t('bookings.address'), value: b.location.label }] : []),
                            ...[[b.location.street, b.location.buildingNumber, b.location.floor, b.location.apartment].filter(Boolean).join(' · ')]
                              .filter(Boolean)
                              .map((v) => ({ label: t('bookings.street'), value: v })),
                            ...(b.location.landmark ? [{ label: t('bookings.landmark'), value: b.location.landmark }] : []),
                            ...(b.location.accessInstructions ? [{ label: t('bookings.access'), value: b.location.accessInstructions }] : []),
                            ...(b.location.gateCode ? [{ label: t('bookings.gateCode'), value: b.location.gateCode }] : []),
                            ...(b.location.parkingDetails ? [{ label: t('bookings.parking'), value: b.location.parkingDetails }] : []),
                            ...(b.location.notes ? [{ label: t('employees.notes'), value: b.location.notes }] : []),
                          ]}
                        />
                      </SimpleGrid>
                    </SectionCard>

                    {visitStarted && (
                      <SimpleGrid cols={{ base: 1, md: data.arrival ? 2 : 1 }} spacing="md">
                        <VisitCard booking={data} />
                        <PhotosCard photos={data.photos} />
                      </SimpleGrid>
                    )}

                    <SectionCard title={t('bookings.services')} icon={<IconListDetails size={18} />}>
                      <Table verticalSpacing="xs" highlightOnHover={false}>
                        <Table.Tbody>
                          {b.lines.map((line) => (
                            <Table.Tr key={`${line.kind}-${line.itemId}`}>
                              <Table.Td>
                                <Group gap={6}>
                                  <Text size="sm" fw={line.kind === 'Package' ? 600 : 400}>
                                    {line.name}
                                  </Text>
                                  {line.kind === 'Extra' && (
                                    <Badge size="xs" variant="light">
                                      {t('availability.extras')}
                                    </Badge>
                                  )}
                                </Group>
                              </Table.Td>
                              <Table.Td c="dimmed">
                                {line.durationMinutes} {t('common.minutes')}
                              </Table.Td>
                              <Table.Td ta="end">
                                <Money value={line.price} size="sm" />
                              </Table.Td>
                            </Table.Tr>
                          ))}
                          {b.discount > 0 && (
                            <>
                              <Table.Tr>
                                <Table.Td c="dimmed">{t('bookings.subtotal')}</Table.Td>
                                <Table.Td />
                                <Table.Td ta="end">
                                  <Money value={b.subtotal} size="sm" />
                                </Table.Td>
                              </Table.Tr>
                              <Table.Tr>
                                <Table.Td>
                                  <Group gap={6}>
                                    <Text size="sm">{t('bookings.discount')}</Text>
                                    {b.couponCode && (
                                      <Badge size="xs" variant="light" color="green" ff="var(--app-mono)">
                                        {b.couponCode}
                                      </Badge>
                                    )}
                                  </Group>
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
                            <Table.Td ta="end">
                              <Money value={b.totalPrice} currency={t('common.jod')} fw={700} size="lg" />
                            </Table.Td>
                          </Table.Tr>
                        </Table.Tbody>
                      </Table>
                    </SectionCard>

                    {b.status === 'Completed' && (
                      <SectionCard title={t('bookings.rating')} icon={<IconStar size={18} />}>
                        {data.rating ? (
                          <Stack gap={4}>
                            <Group gap="xs">
                              <Rating value={data.rating.score} readOnly color="gold" />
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
                      </SectionCard>
                    )}
                  </Stack>
                </Grid.Col>

                <Grid.Col span={{ base: 12, lg: 4 }}>
                  <Stack gap="md">
                    <PaymentCard booking={data} />

                    <SectionCard title={t('bookings.statusHistory')} icon={<IconHistory size={18} />}>
                      <Timeline bulletSize={22} lineWidth={2} active={data.statusHistory.length}>
                        {data.statusHistory.map((c, i) => {
                          const style = bookingStatus[c.to];
                          const Icon = style.icon;
                          return (
                            <Timeline.Item
                              key={i}
                              color={style.color}
                              bullet={<Icon size={12} />}
                              title={<Text size="sm" fw={600}>{t(style.labelKey)}</Text>}
                            >
                              <Text size="xs" c="dimmed">
                                {formatDateTime(c.at)} · {t(`bookings.actors.${c.actorRole}`)}
                              </Text>
                              {c.reason && <Text size="sm">{c.reason}</Text>}
                            </Timeline.Item>
                          );
                        })}
                      </Timeline>
                    </SectionCard>

                    <SectionCard title={t('bookings.assignmentHistory')} icon={<IconArrowsExchange size={18} />}>
                      {data.assignmentHistory.length === 0 ? (
                        <Text size="sm" c="dimmed">
                          —
                        </Text>
                      ) : (
                        <Timeline bulletSize={14} lineWidth={2} active={data.assignmentHistory.length}>
                          {data.assignmentHistory.map((c, i) => (
                            <Timeline.Item
                              key={i}
                              title={<Text size="sm" fw={600}>{t(`bookings.kinds.${c.kind}`)}</Text>}
                              color={c.kind === 'Flagged' ? 'orange' : undefined}
                            >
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
                      )}
                    </SectionCard>
                  </Stack>
                </Grid.Col>
              </Grid>
            </Stack>

            {action === 'assign' && <AssignModal booking={data} onClose={() => setAction(null)} />}
            {action === 'reschedule' && <RescheduleModal booking={data} onClose={() => setAction(null)} />}
            {action === 'cancel' && <CancelModal booking={data} onClose={() => setAction(null)} />}
            {action === 'arrival' && <ArrivalModal booking={data} onClose={() => setAction(null)} />}
          </>
        );
      }}
    </QueryState>
  );
}

/**
 * Where the visit is: Confirmed → On the way → Arrived → Service started → Completed, with the time each step was
 * reached. A cancelled or "customer unavailable" booking shows how far it got and then its ending.
 */
function ProgressCard({ booking }: { booking: AdminBooking }) {
  const { t } = useTranslation();
  const orientation = useMatches<'horizontal' | 'vertical'>({ base: 'vertical', sm: 'horizontal' });
  const status = booking.booking.status;
  const reachedAt = new Map<BookingStatus, string>();
  for (const change of booking.statusHistory) reachedAt.set(change.to, change.at);
  const ended = status === 'Cancelled' || status === 'CustomerUnavailable';
  const lastReached = Math.max(0, ...progress.map((s, i) => (reachedAt.has(s) || s === status ? i : 0)));
  // Stepper "active" is the step in progress; a completed visit marks every step done.
  const active = status === 'Completed' ? progress.length : ended ? lastReached + 1 : lastReached;
  const endStyle = ended ? bookingStatus[status] : null;

  return (
    <SectionCard title={t('bookings.progress')} icon={<IconMapPinCheck size={18} />}>
      <Stepper
        active={active}
        size="sm"
        iconSize={34}
        orientation={orientation}
        color={ended ? 'gray' : 'green'}
        allowNextStepsSelect={false}
      >
        {progress.map((s) => {
          const Icon = bookingStatus[s].icon;
          return (
            <Stepper.Step
              key={s}
              icon={<Icon size={16} />}
              completedIcon={<Icon size={16} />}
              label={t(bookingStatus[s].labelKey)}
              description={reachedAt.has(s) ? formatTime(reachedAt.get(s)!) : undefined}
            />
          );
        })}
      </Stepper>
      {endStyle && (
        <Group gap="xs" mt="md">
          <ThemeIcon size={26} radius="xl" variant="light" color={endStyle.color}>
            <endStyle.icon size={15} />
          </ThemeIcon>
          <Text size="sm" fw={600}>
            {t(endStyle.labelKey)}
          </Text>
          {reachedAt.has(status) && (
            <Text size="sm" c="dimmed">
              {formatDateTime(reachedAt.get(status)!)}
            </Text>
          )}
        </Group>
      )}
    </SectionCard>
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
