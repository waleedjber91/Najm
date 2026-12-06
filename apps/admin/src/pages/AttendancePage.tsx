import {
  ActionIcon,
  Badge,
  Button,
  Card,
  Group,
  Modal,
  Progress,
  SegmentedControl,
  SimpleGrid,
  Stack,
  Text,
  TextInput,
  Textarea,
  ThemeIcon,
  VisuallyHidden,
} from '@mantine/core';
import { DatePickerInput, TimeInput } from '@mantine/dates';
import { IconChevronLeft, IconChevronRight, IconClipboardCheck } from '@tabler/icons-react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import dayjs from 'dayjs';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { api, query } from '../api/client';
import { type AttendanceCounts, type AttendanceDay, type AttendanceRow, type AttendanceStatus, attendanceStatuses } from '../api/types';
import { DataTable, EmptyState, EntityLink, PageHeader, QueryState, type Column } from '../components/ui';
import { attendanceStatus } from '../theme/status';
import { DownloadButton } from '../components/downloads';
import { notifyError, notifySaved } from '../lib/feedback';
import { businessIso, businessToday, formatTime, inBusinessTime } from '../lib/format';

export function AttendanceBadge({ row }: { row: AttendanceRow }) {
  const { t } = useTranslation();
  if (!row.status) {
    return (
      <Badge color="gray" variant="outline">
        {t('attendance.notRecorded')}
      </Badge>
    );
  }
  const style = attendanceStatus[row.status];
  const Icon = style.icon;
  return (
    <Group gap={4}>
      <Badge color={style.color} leftSection={<Icon size={12} />}>
        {t(style.labelKey)}
      </Badge>
      {row.lateMinutes ? (
        <Badge color="orange" variant="outline">
          {t('attendance.lateBy', { count: row.lateMinutes })}
        </Badge>
      ) : null}
    </Group>
  );
}

/** Shifts, how many are recorded (with a progress bar), and the count per status. */
export function AttendanceCountsBar({ counts }: { counts: AttendanceCounts }) {
  const { t } = useTranslation();
  const statuses: [AttendanceStatus, number][] = [
    ['Present', counts.present],
    ['Late', counts.late],
    ['Absent', counts.absent],
    ['Excused', counts.excused],
  ];
  const recordedShare = counts.shifts ? (counts.recorded / counts.shifts) * 100 : 0;
  return (
    <SimpleGrid cols={{ base: 2, sm: 3, lg: 6 }} spacing="md" mb="md">
      <Card padding="md" style={{ gridColumn: 'span 2' }}>
        <Group justify="space-between" mb={6}>
          <Text size="xs" c="dimmed" fw={500}>
            {t('attendance.recorded')}
          </Text>
          <Text size="xs" c="dimmed" className="tabular">
            {Math.round(recordedShare)}%
          </Text>
        </Group>
        <Text fw={700} fz={24} className="tabular" mb={8}>
          {counts.recorded} <Text span c="dimmed" fz="md" fw={500}>/ {counts.shifts} {t('attendance.shifts')}</Text>
        </Text>
        <Progress value={recordedShare} size="sm" color={recordedShare === 100 ? 'green' : 'brand'} aria-label={t('attendance.recorded')} />
      </Card>
      {statuses.map(([status, value]) => {
        const style = attendanceStatus[status];
        const Icon = style.icon;
        return (
          <Card key={status} padding="md">
            <Group justify="space-between" wrap="nowrap" mb={4}>
              <Text size="xs" c="dimmed" fw={500}>
                {t(style.labelKey)}
              </Text>
              <ThemeIcon size={26} radius="md" variant="light" color={style.color}>
                <Icon size={15} />
              </ThemeIcon>
            </Group>
            <Text fw={700} fz={24} className="tabular">
              {value}
            </Text>
          </Card>
        );
      })}
    </SimpleGrid>
  );
}

/** Daily attendance sheet: every shift of the day, recorded or adjusted by an admin. */
export function AttendancePage() {
  const { t, i18n } = useTranslation();
  const [date, setDate] = useState<string | null>(businessToday());
  const day = date ?? businessToday();
  const [editing, setEditing] = useState<AttendanceRow | null>(null);
  const url = `/admin/attendance${query({ date: day })}`;
  const sheet = useQuery({ queryKey: ['/admin/attendance', url], queryFn: () => api.get<AttendanceDay>(url) });
  const shift = (days: number) => setDate(dayjs(day).add(days, 'day').format('YYYY-MM-DD'));
  const [Prev, Next] = i18n.dir() === 'rtl' ? [IconChevronRight, IconChevronLeft] : [IconChevronLeft, IconChevronRight];

  return (
    <>
      <PageHeader title={t('attendance.title')} subtitle={t('attendance.subtitle')}>
        <DownloadButton path={`/admin/attendance/export${query({ from: day, to: day })}`} fileName={`attendance-${day}.csv`} label={t('attendance.export')} />
      </PageHeader>
      <Card padding="sm" mb="md">
        <Group gap="xs">
          <ActionIcon variant="default" size="lg" aria-label={t('attendance.previousDay')} onClick={() => shift(-1)}>
            <Prev size={16} />
          </ActionIcon>
          <DatePickerInput aria-label={t('attendance.date')} value={date} onChange={setDate} w={200} valueFormat="ddd D MMM YYYY" />
          <ActionIcon variant="default" size="lg" aria-label={t('attendance.nextDay')} onClick={() => shift(1)}>
            <Next size={16} />
          </ActionIcon>
          {day !== businessToday() && (
            <Button variant="subtle" size="compact-sm" onClick={() => setDate(businessToday())}>
              {t('bookings.today')}
            </Button>
          )}
        </Group>
      </Card>
      <QueryState query={sheet}>
        {(data) => (
          <>
            <AttendanceCountsBar counts={data.counts} />
            <AttendanceTable rows={data.shifts} onEdit={setEditing} showEmployee loadedAt={sheet.dataUpdatedAt} />
          </>
        )}
      </QueryState>
      {editing && <AttendanceForm row={editing} onClose={() => setEditing(null)} />}
    </>
  );
}

export function AttendanceTable({
  rows,
  onEdit,
  showEmployee,
  loadedAt,
}: {
  rows: AttendanceRow[];
  onEdit: (row: AttendanceRow) => void;
  showEmployee?: boolean;
  /** When the rows were loaded: ended shifts without a record are highlighted. */
  loadedAt?: number;
}) {
  const { t } = useTranslation();
  const missing = (row: AttendanceRow) => !!loadedAt && !row.status && new Date(row.shiftEndsAt).getTime() < loadedAt;
  const columns: Column<AttendanceRow>[] = [
    showEmployee
      ? {
          key: 'employee',
          header: t('attendance.employee'),
          render: (row) => <EntityLink to={`/employees/${row.employeeId}`} name={row.employeeName} sub={row.employeeCode} color="indigo" />,
        }
      : { key: 'date', header: t('common.date'), nowrap: true, render: (row) => inBusinessTime(row.shiftStartsAt).format('ddd D MMM') },
    {
      key: 'shift',
      header: t('attendance.shift'),
      nowrap: true,
      render: (row) => (
        <Text size="sm" fw={500} className="tabular">
          <span dir="ltr">
            {formatTime(row.shiftStartsAt)}–{formatTime(row.shiftEndsAt)}
          </span>
        </Text>
      ),
    },
    { key: 'status', header: t('common.status'), render: (row) => <AttendanceBadge row={row} /> },
    {
      key: 'actual',
      header: t('attendance.actual'),
      nowrap: true,
      render: (row) => (
        <Text size="sm" c={row.actualStart ? undefined : 'dimmed'} className="tabular">
          <span dir="ltr">
            {row.actualStart ? formatTime(row.actualStart) : '—'}–{row.actualEnd ? formatTime(row.actualEnd) : '—'}
          </span>
        </Text>
      ),
    },
    {
      key: 'notes',
      header: t('attendance.notes'),
      render: (row) => (
        <>
          <Text size="sm" lineClamp={2}>
            {row.notes}
          </Text>
          {row.adjustments > 0 && (
            <Text size="xs" c="dimmed">
              {t('attendance.adjusted', { count: row.adjustments, reason: row.adjustmentReason })}
            </Text>
          )}
        </>
      ),
    },
    {
      key: 'action',
      header: <VisuallyHidden>{t('common.actions')}</VisuallyHidden>,
      align: 'end',
      render: (row) => (
        <Button size="xs" variant={row.status ? 'default' : 'filled'} color={missing(row) ? 'orange' : undefined} onClick={() => onEdit(row)}>
          {row.status ? t('attendance.adjust') : t('attendance.record')}
        </Button>
      ),
    },
  ];
  return (
    <DataTable
      columns={columns}
      rows={rows}
      rowKey={(row) => row.shiftId}
      rowStyle={(row) => (missing(row) ? { backgroundColor: 'var(--mantine-color-orange-light)' } : undefined)}
      minWidth={760}
      empty={<EmptyState compact icon={<IconClipboardCheck size={20} />} title={t('attendance.noShifts')} />}
    />
  );
}

const timeOf = (value: string | null) => (value ? inBusinessTime(value).format('HH:mm') : '');

/** Record or adjust one shift's attendance. Times are entered in business time on the shift's date. */
export function AttendanceForm({ row, onClose }: { row: AttendanceRow; onClose: () => void }) {
  const { t } = useTranslation();
  const queryClient = useQueryClient();
  const [status, setStatus] = useState<AttendanceStatus>(row.status ?? 'Present');
  const [start, setStart] = useState(timeOf(row.actualStart) || (row.status ? '' : timeOf(row.shiftStartsAt)));
  const [end, setEnd] = useState(timeOf(row.actualEnd));
  const [notes, setNotes] = useState(row.notes ?? '');
  const [reason, setReason] = useState('');
  const worked = status === 'Present' || status === 'Late';
  const shiftDate = inBusinessTime(row.shiftStartsAt).format('YYYY-MM-DD');

  // A time earlier than the shift start on an overnight shift belongs to the next day.
  const toIso = (time: string) => {
    if (!time) return null;
    const sameDay = businessIso(shiftDate, time);
    const endsNextDay = inBusinessTime(row.shiftEndsAt).format('YYYY-MM-DD') !== shiftDate;
    return endsNextDay && time < timeOf(row.shiftStartsAt) ? businessIso(inBusinessTime(row.shiftEndsAt).format('YYYY-MM-DD'), time) : sameDay;
  };

  const save = useMutation({
    mutationFn: () =>
      api.put<AttendanceRow>(`/admin/employees/${row.employeeId}/attendance/${row.shiftId}`, {
        status,
        actualStart: worked ? toIso(start) : null,
        actualEnd: worked ? toIso(end) : null,
        notes: notes || null,
        reason: reason || null,
      }),
    onSuccess: async () => {
      await queryClient.invalidateQueries({ queryKey: ['/admin/attendance'] });
      await queryClient.invalidateQueries({ queryKey: ['/admin/employees', row.employeeId, 'attendance'] });
      notifySaved();
      onClose();
    },
    onError: notifyError,
  });

  return (
    <Modal opened onClose={onClose} title={t('attendance.recordTitle', { name: row.employeeName })}>
      <form
        onSubmit={(e) => {
          e.preventDefault();
          save.mutate();
        }}
      >
        <Stack>
          <Text size="sm" c="dimmed">
            {inBusinessTime(row.shiftStartsAt).format('ddd D MMM YYYY')} ·{' '}
            <span dir="ltr">
              {formatTime(row.shiftStartsAt)}–{formatTime(row.shiftEndsAt)}
            </span>
          </Text>
          <SegmentedControl
            aria-label={t('common.status')}
            value={status}
            onChange={(v) => setStatus(v as AttendanceStatus)}
            data={attendanceStatuses.map((s) => ({ value: s, label: t(`attendance.statuses.${s}`) }))}
            fullWidth
          />
          {worked && (
            <Group grow>
              <TimeInput label={t('attendance.actualStart')} value={start} onChange={(e) => setStart(e.currentTarget.value)} />
              <TimeInput label={t('attendance.actualEnd')} value={end} onChange={(e) => setEnd(e.currentTarget.value)} />
            </Group>
          )}
          {worked && (
            <Text size="xs" c="dimmed">
              {t('attendance.timesHint')}
            </Text>
          )}
          <Textarea label={t('attendance.notes')} value={notes} onChange={(e) => setNotes(e.currentTarget.value)} maxLength={500} autosize minRows={2} />
          {row.status && (
            <TextInput
              label={t('attendance.reason')}
              description={t('attendance.reasonHint')}
              value={reason}
              onChange={(e) => setReason(e.currentTarget.value)}
              maxLength={200}
              required
            />
          )}
          <Group justify="flex-end">
            <Button variant="default" onClick={onClose}>
              {t('common.cancel')}
            </Button>
            <Button type="submit" loading={save.isPending}>
              {t('common.save')}
            </Button>
          </Group>
        </Stack>
      </form>
    </Modal>
  );
}
