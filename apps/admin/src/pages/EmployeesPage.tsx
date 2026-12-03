import { ActionIcon, Alert, Button, Group, Modal, Stack, Switch, Table, Text, TextInput } from '@mantine/core';
import { useForm } from '@mantine/form';
import { IconCalendarTime, IconPencil, IconPlus } from '@tabler/icons-react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Link } from 'react-router';
import { api } from '../api/client';
import type { Employee, WithImpact } from '../api/types';
import { PageHeader, QueryState, StatusBadge } from '../components/common';
import { notifyError, notifyImpact, notifySaved } from '../lib/feedback';

const endpoint = '/admin/employees';

export function EmployeesPage() {
  const { t } = useTranslation();
  const employees = useQuery({ queryKey: [endpoint], queryFn: () => api.get<Employee[]>(endpoint) });
  const [editing, setEditing] = useState<Employee | 'new' | null>(null);
  const [search, setSearch] = useState('');
  const term = search.trim().toLowerCase();

  return (
    <>
      <PageHeader title={t('nav.employees')}>
        <TextInput placeholder={t('common.search')} value={search} onChange={(e) => setSearch(e.currentTarget.value)} w={220} />
        <Button leftSection={<IconPlus size={16} />} onClick={() => setEditing('new')}>
          {t('common.add')}
        </Button>
      </PageHeader>
      <QueryState query={employees} isEmpty={(d) => d.length === 0}>
        {(data) => (
          <Table striped highlightOnHover withTableBorder>
            <Table.Thead>
              <Table.Tr>
                <Table.Th>{t('employees.code')}</Table.Th>
                <Table.Th>{t('employees.fullName')}</Table.Th>
                <Table.Th>{t('employees.mobile')}</Table.Th>
                <Table.Th>{t('common.status')}</Table.Th>
                <Table.Th />
              </Table.Tr>
            </Table.Thead>
            <Table.Tbody>
              {data
                .filter(
                  (e) =>
                    !term ||
                    e.fullName.toLowerCase().includes(term) ||
                    e.employeeCode.toLowerCase().includes(term) ||
                    e.mobile.includes(term),
                )
                .map((employee) => (
                  <Table.Tr key={employee.id}>
                    <Table.Td>
                      <Text ff="monospace">{employee.employeeCode}</Text>
                    </Table.Td>
                    <Table.Td>
                      <Text component={Link} to={`/employees/${employee.id}`} fw={500} c="brand">
                        {employee.fullName}
                      </Text>
                    </Table.Td>
                    <Table.Td dir="ltr" style={{ textAlign: 'start' }}>
                      {employee.mobile}
                    </Table.Td>
                    <Table.Td>
                      <StatusBadge active={employee.isActive} />
                    </Table.Td>
                    <Table.Td>
                      <Group gap={4} wrap="nowrap">
                        <ActionIcon
                          variant="subtle"
                          component={Link}
                          to={`/employees/${employee.id}`}
                          aria-label={t('employees.shifts')}
                        >
                          <IconCalendarTime size={16} />
                        </ActionIcon>
                        <ActionIcon variant="subtle" aria-label={t('common.edit')} onClick={() => setEditing(employee)}>
                          <IconPencil size={16} />
                        </ActionIcon>
                      </Group>
                    </Table.Td>
                  </Table.Tr>
                ))}
            </Table.Tbody>
          </Table>
        )}
      </QueryState>
      {editing && <EmployeeForm item={editing === 'new' ? null : editing} onClose={() => setEditing(null)} />}
    </>
  );
}

interface EmployeeValues {
  mobile: string;
  employeeCode: string;
  fullName: string;
  isActive: boolean;
}

export function EmployeeForm({ item, onClose }: { item: Employee | null; onClose: () => void }) {
  const { t } = useTranslation();
  const queryClient = useQueryClient();
  const form = useForm<EmployeeValues>({
    initialValues: {
      mobile: item?.mobile ?? '',
      employeeCode: item?.employeeCode ?? '',
      fullName: item?.fullName ?? '',
      isActive: item?.isActive ?? true,
    },
  });

  const save = useMutation({
    mutationFn: async (values: EmployeeValues) => {
      if (!item) {
        await api.post(endpoint, { mobile: values.mobile, employeeCode: values.employeeCode, fullName: values.fullName });
        return 0;
      }
      const result = await api.put<WithImpact>(`${endpoint}/${item.id}`, {
        employeeCode: values.employeeCode,
        fullName: values.fullName,
        isActive: values.isActive,
      });
      return result.affectedReservations;
    },
    onSuccess: async (affected) => {
      await queryClient.invalidateQueries({ queryKey: [endpoint] });
      notifySaved();
      notifyImpact(affected);
      onClose();
    },
    onError: notifyError,
  });

  return (
    <Modal opened onClose={onClose} title={item ? t('employees.editTitle') : t('employees.newTitle')}>
      <form onSubmit={form.onSubmit((values) => save.mutate(values))}>
        <Stack>
          <TextInput label={t('employees.fullName')} required data-autofocus {...form.getInputProps('fullName')} />
          <TextInput
            label={t('employees.code')}
            description={t('employees.codeHint')}
            dir="ltr"
            required
            {...form.getInputProps('employeeCode')}
            onChange={(e) => form.setFieldValue('employeeCode', e.currentTarget.value.toUpperCase())}
          />
          <TextInput
            label={t('employees.mobile')}
            description={t('employees.mobileHint')}
            dir="ltr"
            inputMode="tel"
            required
            disabled={!!item}
            {...form.getInputProps('mobile')}
          />
          {item && (
            <>
              <Switch label={t('common.active')} {...form.getInputProps('isActive', { type: 'checkbox' })} />
              {item.isActive && !form.values.isActive && <Alert color="orange">{t('employees.deactivateWarning')}</Alert>}
            </>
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
