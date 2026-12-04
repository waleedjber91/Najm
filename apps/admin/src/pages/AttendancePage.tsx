import { Badge, Button, Card, Group, Modal, SegmentedControl, SimpleGrid, Stack, Table, Text, TextInput, Textarea } from '@mantine/core';
import { DatePickerInput, TimeInput } from '@mantine/dates';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Link } from 'react-router';
import { api, query } from '../api/client';
import { type AttendanceCounts, type AttendanceDay, type AttendanceRow, type AttendanceStatus, attendanceStatuses } from '../api/types';
import { PageHeader, QueryState } from '../components/common';
import { DownloadButton } from '../components/downloads';
import { notifyError, notifySaved } from '../lib/feedback';
import { businessIso, businessToday, formatTime, inBusinessTime } from '../lib/format';

const statusColor: Record<AttendanceStatus, string> = { Present: 'green', Late: 'orange', Absent: 'red', Excused: 'gray' };

export function AttendanceBadge({ row }: { row: AttendanceRow }) {
  const { t } = useTranslation();
  if (!row.status) {
    return (
      <Badge color="gray" variant="outline">
        {t('attendance.notRecorded')}
      </Badge>
    );
  }
  return (
    <Group gap={4}>
      <Badge color={statusColor[row.status]} variant="light">
        {t(`attendance.statuses.${row.status}`)}
      </Badge>
      {row.lateMinutes ? (
        <Badge color="orange" variant="outline">
          {t('attendance.lateBy', { count: row.lateMinutes })}
        </Badge>
      ) : null}
    </Group>
  );
}

export function AttendanceCountsBar({ counts }: { counts: AttendanceCounts }) {
  const { t } = useTranslation();
  const items: [string, number, string?][] = [
    [t('attendance.shifts'), counts.shifts],
    [t('attendance.recorded'), counts.recorded],
    [t('attendance.statuses.Present'), counts.present, 'green'],
    [t('attendance.statuses.Late'), counts.late, 'orange'],
    [t('attendance.statuses.Absent'), counts.absent, 'red'],
    [t('attendance.statuses.Excused'), counts.excused, 'gray'],
  ];
  return (
    <SimpleGrid cols={{ base: 3, md: 6 }} mb="md">
      {items.map(([label, value, color]) => (
        <Card key={label} withBorder padding="sm">
          <Text size="xs" c="dimmed">
            {label}
          </Text>
          <Text fw={700} fz="xl" c={color}>
            {value}
          </Text>
        </Card>
      ))}
    </SimpleGrid>
  );
}

/** Daily attendance sheet: every shift of the day, recorded or adjusted by an admin. */
export function AttendancePage() {
  const { t } = useTranslation();
  const [date, setDate] = useState<string | null>(businessToday());
  const day = date ?? businessToday();
  const [editing, setEditing] = useState<AttendanceRow | null>(null);
  const url = `/admin/attendance${query({ date: day })}`;
  const sheet = useQuery({ queryKey: ['/admin/attendance', url], queryFn: () => api.get<AttendanceDay>(url) });

  return (
    <>
      <PageHeader title={t('attendance.title')}>
        <DownloadButton path={`/admin/attendance/export${query({ from: day, to: day })}`} fileName={`attendance-${day}.csv`} label={t('attendance.export')} />
      </PageHeader>
      <DatePickerInput label={t('attendance.date')} value={date} onChange={setDate} w={220} mb="md" />
      <QueryState query={sheet}>
        {(data) => (
          <>
            <AttendanceCountsBar counts={data.counts} />
            <AttendanceTable rows={data.shifts} onEdit={setEditing} showEmployee />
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
}: {
  rows: AttendanceRow[];
  onEdit: (row: AttendanceRow) => void;
  showEmployee?: boolean;
}) {
  const { t } = useTranslation();
  if (rows.length === 0) {
    return <Text c="dimmed">{t('common.empty')}</Text>;
  }
  return (
    <Table.ScrollContainer minWidth={720}>
      <Table highlightOnHover>
        <Table.Thead>
          <Table.Tr>
            {showEmployee ? <Table.Th>{t('attendance.employee')}</Table.Th> : <Table.Th>{t('common.date')}</Table.Th>}
            <Table.Th>{t('attendance.shift')}</Table.Th>
            <Table.Th>{t('common.status')}</Table.Th>
            <Table.Th>{t('attendance.actual')}</Table.Th>
            <Table.Th>{t('attendance.notes')}</Table.Th>
            <Table.Th />
          </Table.Tr>
        </Table.Thead>
        <Table.Tbody>
          {rows.map((row) => (
            <Table.Tr key={row.shiftId}>
              <Table.Td>
                {showEmployee ? (
                  <Text component={Link} to={`/employees/${row.employeeId}`} size="sm">
                    {row.employeeName} <Text span c="dimmed" size="xs">({row.employeeCode})</Text>
                  </Text>
                ) : (
                  inBusinessTime(row.shiftStartsAt).format('ddd D MMM')
                )}
              </Table.Td>
              <Table.Td dir="ltr">
                {formatTime(row.shiftStartsAt)}–{formatTime(row.shiftEndsAt)}
              </Table.Td>
              <Table.Td>
                <AttendanceBadge row={row} />
              </Table.Td>
              <Table.Td dir="ltr">
                {row.actualStart ? formatTime(row.actualStart) : '—'}–{row.actualEnd ? formatTime(row.actualEnd) : '—'}
              </Table.Td>
              <Table.Td>
                <Text size="sm" lineClamp={2}>
                  {row.notes}
                </Text>
                {row.adjustments > 0 && (
                  <Text size="xs" c="dimmed">
                    {t('attendance.adjusted', { count: row.adjustments, reason: row.adjustmentReason })}
                  </Text>
                )}
              </Table.Td>
              <Table.Td>
                <Button size="xs" variant={row.status ? 'default' : 'filled'} onClick={() => onEdit(row)}>
                  {row.status ? t('attendance.adjust') : t('attendance.record')}
                </Button>
              </Table.Td>
            </Table.Tr>
          ))}
        </Table.Tbody>
      </Table>
    </Table.ScrollContainer>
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
