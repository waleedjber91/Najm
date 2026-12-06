import {
  ActionIcon,
  Avatar,
  Button,
  Card,
  Group,
  Modal,
  NumberInput,
  SimpleGrid,
  Stack,
  Table,
  Tabs,
  Text,
  TextInput,
  Textarea,
  Title,
} from '@mantine/core';
import { DatePickerInput, TimeInput } from '@mantine/dates';
import {
  IconCalendarOff,
  IconCalendarTime,
  IconChevronLeft,
  IconChevronRight,
  IconClipboardCheck,
  IconCopy,
  IconPencil,
  IconPlus,
  IconTrash,
  IconX,
} from '@tabler/icons-react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import dayjs from 'dayjs';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { useParams } from 'react-router';
import { api, query } from '../api/client';
import type { AttendanceHistory, AttendanceRow, Employee, Shift, Unavailability, WithImpact } from '../api/types';
import { PageHeader, QueryState, StatusBadge } from '../components/ui';
import { confirmAction, notifyError, notifyImpact, notifySaved } from '../lib/feedback';
import { businessIso, businessToday, formatDateTime, formatTime, inBusinessTime, initialOf } from '../lib/format';
import { AttendanceCountsBar, AttendanceForm, AttendanceTable } from './AttendancePage';
import { EmployeeForm } from './EmployeesPage';

/** Weeks start on Saturday (Jordanian weekend is Friday–Saturday; Saturday is the first working day). */
function weekStart(date: string) {
  const d = dayjs(date);
  return d.subtract((d.day() + 1) % 7, 'day').format('YYYY-MM-DD');
}

export function EmployeeDetailPage() {
  const { id = '' } = useParams();
  const { t } = useTranslation();
  const employee = useQuery({ queryKey: ['/admin/employees', id], queryFn: () => api.get<Employee>(`/admin/employees/${id}`) });
  const [editing, setEditing] = useState(false);

  return (
    <QueryState query={employee}>
      {(e) => (
        <>
          <PageHeader
            breadcrumbs={[{ label: t('nav.employees'), to: '/employees' }, { label: e.fullName }]}
            title={
              <Group gap="md" wrap="nowrap">
                <Avatar size={52} radius="xl" color="indigo" variant="light">
                  {initialOf(e.fullName)}
                </Avatar>
                <div>
                  <Title order={2}>{e.fullName}</Title>
                  <Group gap="xs">
                    <Text size="sm" c="dimmed" ff="var(--app-mono)">
                      {e.employeeCode}
                    </Text>
                    <Text size="sm" c="dimmed">
                      ·
                    </Text>
                    <Text size="sm" c="dimmed" dir="ltr" className="tabular">
                      {e.mobile}
                    </Text>
                  </Group>
                </div>
              </Group>
            }
            badge={<StatusBadge active={e.isActive} />}
          >
            <Button variant="default" leftSection={<IconPencil size={16} />} onClick={() => setEditing(true)}>
              {t('common.edit')}
            </Button>
          </PageHeader>
          <Tabs defaultValue="shifts" keepMounted={false} variant="pills" radius="md">
            <Tabs.List mb="md">
              <Tabs.Tab value="shifts" leftSection={<IconCalendarTime size={16} />}>
                {t('employees.shifts')}
              </Tabs.Tab>
              <Tabs.Tab value="unavailability" leftSection={<IconCalendarOff size={16} />}>
                {t('employees.unavailability')}
              </Tabs.Tab>
              <Tabs.Tab value="attendance" leftSection={<IconClipboardCheck size={16} />}>
                {t('attendance.history')}
              </Tabs.Tab>
            </Tabs.List>
            <Tabs.Panel value="shifts">
              <ShiftsPanel employee={e} />
            </Tabs.Panel>
            <Tabs.Panel value="unavailability">
              <UnavailabilityPanel employee={e} />
            </Tabs.Panel>
            <Tabs.Panel value="attendance">
              <AttendancePanel employee={e} />
            </Tabs.Panel>
          </Tabs>
          {editing && (
            <EmployeeForm
              item={e}
              onClose={() => {
                setEditing(false);
                void employee.refetch();
              }}
            />
          )}
        </>
      )}
    </QueryState>
  );
}

// ---- shifts ----

function ShiftsPanel({ employee }: { employee: Employee }) {
  const { t, i18n } = useTranslation();
  const queryClient = useQueryClient();
  const [week, setWeek] = useState(() => weekStart(businessToday()));
  const [editing, setEditing] = useState<Shift | { date: string } | null>(null);
  const [copying, setCopying] = useState(false);
  const base = `/admin/employees/${employee.id}/shifts`;
  const days = Array.from({ length: 7 }, (_, i) => dayjs(week).add(i, 'day').format('YYYY-MM-DD'));
  const shifts = useQuery({
    queryKey: [base, week],
    queryFn: () =>
      api.get<Shift[]>(`${base}${query({ from: businessIso(week, '00:00'), to: businessIso(dayjs(week).add(7, 'day').format('YYYY-MM-DD'), '00:00') })}`),
  });

  const cancel = useMutation({
    mutationFn: (shift: Shift) => api.delete<WithImpact>(`${base}/${shift.id}`),
    onSuccess: async (result) => {
      await queryClient.invalidateQueries({ queryKey: [base] });
      notifySaved();
      notifyImpact(result);
    },
    onError: notifyError,
  });

  const [Prev, Next] = i18n.dir() === 'rtl' ? [IconChevronRight, IconChevronLeft] : [IconChevronLeft, IconChevronRight];

  return (
    <Stack>
      <Group justify="space-between">
        <Group gap="xs">
          <ActionIcon variant="default" aria-label={t('employees.previousWeek')} onClick={() => setWeek(dayjs(week).subtract(7, 'day').format('YYYY-MM-DD'))}>
            <Prev size={16} />
          </ActionIcon>
          <Text fw={500}>
            {t('employees.week')} {dayjs(week).format('D MMM YYYY')}
          </Text>
          <ActionIcon variant="default" aria-label={t('employees.nextWeek')} onClick={() => setWeek(dayjs(week).add(7, 'day').format('YYYY-MM-DD'))}>
            <Next size={16} />
          </ActionIcon>
        </Group>
        <Group gap="xs">
          <Button
            variant="default"
            leftSection={<IconCopy size={16} />}
            disabled={!employee.isActive || !shifts.data?.length}
            onClick={() => setCopying(true)}
          >
            {t('repeat.button')}
          </Button>
          <Button leftSection={<IconPlus size={16} />} disabled={!employee.isActive} onClick={() => setEditing({ date: businessToday() })}>
            {t('employees.addShift')}
          </Button>
        </Group>
      </Group>

      <QueryState query={shifts}>
        {(data) => (
          <SimpleGrid cols={{ base: 1, sm: 2, md: 4, lg: 7 }} spacing="xs">
            {days.map((day) => {
              const dayShifts = data.filter((s) => inBusinessTime(s.startsAt).format('YYYY-MM-DD') === day);
              const isToday = day === businessToday();
              return (
                <Card
                  key={day}
                  withBorder
                  padding="xs"
                  shadow="none"
                  style={isToday ? { borderColor: 'var(--mantine-primary-color-filled)', boxShadow: '0 0 0 1px var(--mantine-primary-color-filled)' } : undefined}
                >
                  <Group justify="space-between" mb={6} wrap="nowrap">
                    <Text size="sm" fw={600} c={isToday ? 'brand' : undefined}>
                      {dayjs(day).format('ddd D/M')}
                    </Text>
                    {employee.isActive && (
                      <ActionIcon size="sm" variant="subtle" aria-label={t('employees.addShift')} onClick={() => setEditing({ date: day })}>
                        <IconPlus size={14} />
                      </ActionIcon>
                    )}
                  </Group>
                  <Stack gap={6}>
                    {dayShifts.length === 0 && (
                      <Text size="xs" c="dimmed">
                        —
                      </Text>
                    )}
                    {dayShifts.map((shift) => (
                      <Card
                        key={shift.id}
                        padding={8}
                        shadow="none"
                        style={{
                          backgroundColor: 'var(--mantine-color-indigo-light)',
                          borderColor: 'transparent',
                          borderInlineStart: '3px solid var(--mantine-color-indigo-filled)',
                        }}
                      >
                        <Text size="sm" fw={600} dir="ltr" ta="start" className="tabular" style={{ whiteSpace: 'nowrap' }}>
                          {formatTime(shift.startsAt)}–{formatTime(shift.endsAt)}
                        </Text>
                        {shift.notes && (
                          <Text size="xs" c="dimmed" lineClamp={2}>
                            {shift.notes}
                          </Text>
                        )}
                        <Group gap={0} wrap="nowrap" justify="flex-end" mt={2}>
                          <ActionIcon size="sm" variant="subtle" color="gray" aria-label={t('employees.editShift')} onClick={() => setEditing(shift)}>
                            <IconPencil size={14} />
                          </ActionIcon>
                          <ActionIcon
                            size="sm"
                            variant="subtle"
                            color="red"
                            aria-label={t('employees.cancelShift')}
                            onClick={() => confirmAction(t('employees.cancelShiftConfirm'), () => cancel.mutate(shift))}
                          >
                            <IconX size={14} />
                          </ActionIcon>
                        </Group>
                      </Card>
                    ))}
                  </Stack>
                </Card>
              );
            })}
          </SimpleGrid>
        )}
      </QueryState>

      {editing && <ShiftForm base={base} item={'id' in editing ? editing : null} date={'date' in editing ? editing.date : null} onClose={() => setEditing(null)} />}
      {copying && shifts.data && <CopyWeekForm base={base} shifts={shifts.data} onClose={() => setCopying(false)} />}
    </Stack>
  );
}

/** Copies the shown week's shifts to the following weeks, skipping any that already exist. */
function CopyWeekForm({ base, shifts, onClose }: { base: string; shifts: Shift[]; onClose: () => void }) {
  const { t } = useTranslation();
  const queryClient = useQueryClient();
  const [weeks, setWeeks] = useState<number | string>(4);

  const copy = useMutation({
    mutationFn: async () => {
      const count = Math.max(1, Math.min(12, Number(weeks) || 1));
      const first = inBusinessTime(shifts[0].startsAt).startOf('day');
      const existing = await api.get<Shift[]>(
        `${base}${query({ from: first.add(7, 'day').format(), to: first.add(7 * (count + 1), 'day').format() })}`,
      );
      const taken = new Set(existing.map((s) => new Date(s.startsAt).getTime()));
      let created = 0;
      let skipped = 0;
      for (let week = 1; week <= count; week++) {
        for (const shift of shifts) {
          // Adding days in business time keeps the local clock time.
          const startsAt = inBusinessTime(shift.startsAt).add(7 * week, 'day');
          const endsAt = inBusinessTime(shift.endsAt).add(7 * week, 'day');
          if (taken.has(startsAt.valueOf())) {
            skipped++;
            continue;
          }
          try {
            await api.post(base, { startsAt: startsAt.format(), endsAt: endsAt.format(), notes: shift.notes });
            created++;
          } catch {
            skipped++;
          }
        }
      }
      return { created, skipped };
    },
    onSuccess: async (result) => {
      await queryClient.invalidateQueries({ queryKey: [base] });
      notifySaved(t('repeat.done', result));
      onClose();
    },
    onError: notifyError,
  });

  return (
    <Modal opened onClose={onClose} title={t('repeat.title')}>
      <Stack>
        <Text size="sm" c="dimmed">
          {t('repeat.hint')}
        </Text>
        <NumberInput label={t('repeat.weeks')} value={weeks} onChange={setWeeks} min={1} max={12} allowDecimal={false} />
        <Group justify="flex-end">
          <Button variant="default" onClick={onClose}>
            {t('common.cancel')}
          </Button>
          <Button loading={copy.isPending} onClick={() => copy.mutate()}>
            {t('repeat.button')}
          </Button>
        </Group>
      </Stack>
    </Modal>
  );
}

// ---- attendance ----

function AttendancePanel({ employee }: { employee: Employee }) {
  const today = businessToday();
  const [range, setRange] = useState<[string | null, string | null]>([dayjs(today).subtract(29, 'day').format('YYYY-MM-DD'), today]);
  const [editing, setEditing] = useState<AttendanceRow | null>(null);
  const { t } = useTranslation();
  const from = range[0] ?? today;
  const to = range[1] ?? from;
  const history = useQuery({
    queryKey: ['/admin/employees', employee.id, 'attendance', from, to],
    queryFn: () => api.get<AttendanceHistory>(`/admin/employees/${employee.id}/attendance${query({ from, to })}`),
  });
  return (
    <Stack>
      <DatePickerInput
        type="range"
        label={t('bookings.dates')}
        value={range}
        onChange={setRange}
        allowSingleDateInRange
        maxDate={dayjs(from).add(92, 'day').format('YYYY-MM-DD')}
        w={320}
      />
      <QueryState query={history}>
        {(data) => (
          <>
            <AttendanceCountsBar counts={data.counts} />
            <AttendanceTable rows={[...data.shifts].reverse()} onEdit={setEditing} />
          </>
        )}
      </QueryState>
      {editing && <AttendanceForm row={editing} onClose={() => setEditing(null)} />}
    </Stack>
  );
}

function ShiftForm({ base, item, date, onClose }: { base: string; item: Shift | null; date: string | null; onClose: () => void }) {
  const { t } = useTranslation();
  const queryClient = useQueryClient();
  const [day, setDay] = useState<string | null>(item ? inBusinessTime(item.startsAt).format('YYYY-MM-DD') : date);
  const [start, setStart] = useState(item ? formatTime(item.startsAt) : '10:00');
  const [end, setEnd] = useState(item ? formatTime(item.endsAt) : '18:00');
  const [notes, setNotes] = useState(item?.notes ?? '');

  const save = useMutation({
    mutationFn: async () => {
      const startsAt = businessIso(day!, start);
      // An end time at or before the start means the shift runs past midnight.
      const endDay = end <= start ? dayjs(day).add(1, 'day').format('YYYY-MM-DD') : day!;
      const body = { startsAt, endsAt: businessIso(endDay, end), notes: notes || null };
      if (item) {
        return await api.put<WithImpact>(`${base}/${item.id}`, body);
      }
      await api.post(base, body);
      return null;
    },
    onSuccess: async (affected) => {
      await queryClient.invalidateQueries({ queryKey: [base] });
      notifySaved();
      notifyImpact(affected);
      onClose();
    },
    onError: notifyError,
  });

  return (
    <Modal opened onClose={onClose} title={item ? t('employees.editShift') : t('employees.addShift')}>
      <form
        onSubmit={(e) => {
          e.preventDefault();
          save.mutate();
        }}
      >
        <Stack>
          <DatePickerInput label={t('common.date')} value={day} onChange={setDay} required />
          <Group grow>
            <TimeInput label={t('employees.start')} value={start} onChange={(e) => setStart(e.currentTarget.value)} required />
            <TimeInput label={t('employees.end')} value={end} onChange={(e) => setEnd(e.currentTarget.value)} required />
          </Group>
          <Textarea label={t('employees.notes')} value={notes} onChange={(e) => setNotes(e.currentTarget.value)} maxLength={500} autosize />
          <Group justify="flex-end">
            <Button variant="default" onClick={onClose}>
              {t('common.cancel')}
            </Button>
            <Button type="submit" loading={save.isPending} disabled={!day || !start || !end}>
              {t('common.save')}
            </Button>
          </Group>
        </Stack>
      </form>
    </Modal>
  );
}

// ---- unavailability ----

function UnavailabilityPanel({ employee }: { employee: Employee }) {
  const { t } = useTranslation();
  const queryClient = useQueryClient();
  const base = `/admin/employees/${employee.id}/unavailability`;
  const periods = useQuery({ queryKey: [base], queryFn: () => api.get<Unavailability[]>(base) });
  const [adding, setAdding] = useState(false);

  const remove = useMutation({
    mutationFn: (period: Unavailability) => api.delete(`${base}/${period.id}`),
    onSuccess: async () => {
      await queryClient.invalidateQueries({ queryKey: [base] });
      notifySaved();
    },
    onError: notifyError,
  });

  return (
    <Stack>
      <Group justify="flex-end">
        <Button leftSection={<IconPlus size={16} />} onClick={() => setAdding(true)}>
          {t('employees.addUnavailability')}
        </Button>
      </Group>
      <QueryState query={periods}>
        {(data) =>
          data.length === 0 ? (
            <Text c="dimmed">{t('employees.noUnavailability')}</Text>
          ) : (
            <Table striped withTableBorder>
              <Table.Thead>
                <Table.Tr>
                  <Table.Th>{t('employees.start')}</Table.Th>
                  <Table.Th>{t('employees.end')}</Table.Th>
                  <Table.Th>{t('employees.reason')}</Table.Th>
                  <Table.Th />
                </Table.Tr>
              </Table.Thead>
              <Table.Tbody>
                {data.map((period) => (
                  <Table.Tr key={period.id}>
                    <Table.Td>{formatDateTime(period.startsAt)}</Table.Td>
                    <Table.Td>{formatDateTime(period.endsAt)}</Table.Td>
                    <Table.Td>{period.reason}</Table.Td>
                    <Table.Td>
                      <ActionIcon
                        variant="subtle"
                        color="red"
                        aria-label={t('common.remove')}
                        onClick={() => confirmAction(t('employees.removeUnavailabilityConfirm'), () => remove.mutate(period))}
                      >
                        <IconTrash size={16} />
                      </ActionIcon>
                    </Table.Td>
                  </Table.Tr>
                ))}
              </Table.Tbody>
            </Table>
          )
        }
      </QueryState>
      {adding && <UnavailabilityForm base={base} onClose={() => setAdding(false)} />}
    </Stack>
  );
}

function UnavailabilityForm({ base, onClose }: { base: string; onClose: () => void }) {
  const { t } = useTranslation();
  const queryClient = useQueryClient();
  const today = businessToday();
  const [fromDate, setFromDate] = useState<string | null>(today);
  const [fromTime, setFromTime] = useState('00:00');
  const [toDate, setToDate] = useState<string | null>(today);
  const [toTime, setToTime] = useState('23:59');
  const [reason, setReason] = useState('');

  const save = useMutation({
    mutationFn: () =>
      api.post<WithImpact>(base, {
        startsAt: businessIso(fromDate!, fromTime),
        endsAt: businessIso(toDate!, toTime),
        reason,
      }),
    onSuccess: async (result) => {
      await queryClient.invalidateQueries({ queryKey: [base] });
      notifySaved();
      notifyImpact(result);
      onClose();
    },
    onError: notifyError,
  });

  return (
    <Modal opened onClose={onClose} title={t('employees.addUnavailability')}>
      <form
        onSubmit={(e) => {
          e.preventDefault();
          save.mutate();
        }}
      >
        <Stack>
          <Group grow>
            <DatePickerInput label={t('common.from')} value={fromDate} onChange={setFromDate} required />
            <TimeInput label={t('common.time')} value={fromTime} onChange={(e) => setFromTime(e.currentTarget.value)} required />
          </Group>
          <Group grow>
            <DatePickerInput label={t('common.to')} value={toDate} onChange={setToDate} minDate={fromDate ?? undefined} required />
            <TimeInput label={t('common.time')} value={toTime} onChange={(e) => setToTime(e.currentTarget.value)} required />
          </Group>
          <TextInput label={t('employees.reason')} value={reason} onChange={(e) => setReason(e.currentTarget.value)} maxLength={200} required />
          <Group justify="flex-end">
            <Button variant="default" onClick={onClose}>
              {t('common.cancel')}
            </Button>
            <Button type="submit" loading={save.isPending} disabled={!fromDate || !toDate || !reason.trim()}>
              {t('common.save')}
            </Button>
          </Group>
        </Stack>
      </form>
    </Modal>
  );
}
