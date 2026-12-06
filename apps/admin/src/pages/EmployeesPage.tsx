import { ActionIcon, Alert, Button, Group, Modal, Stack, Switch, Text, TextInput, Tooltip, VisuallyHidden } from '@mantine/core';
import { useForm } from '@mantine/form';
import { IconCalendarTime, IconPencil, IconPlus, IconUsers } from '@tabler/icons-react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Link, useNavigate } from 'react-router';
import { api } from '../api/client';
import type { Employee, WithImpact } from '../api/types';
import { DataTable, EmptyState, EntityLink, ErrorCard, FilterBar, PageHeader, StatusBadge, type Column } from '../components/ui';
import { notifyError, notifyImpact, notifySaved } from '../lib/feedback';

const endpoint = '/admin/employees';

export function EmployeesPage() {
  const { t } = useTranslation();
  const navigate = useNavigate();
  const employees = useQuery({ queryKey: [endpoint], queryFn: () => api.get<Employee[]>(endpoint) });
  const [editing, setEditing] = useState<Employee | 'new' | null>(null);
  const [search, setSearch] = useState('');
  const term = search.trim().toLowerCase();
  const rows = employees.data?.filter(
    (e) => !term || e.fullName.toLowerCase().includes(term) || e.employeeCode.toLowerCase().includes(term) || e.mobile.includes(term),
  );
  const active = employees.data?.filter((e) => e.isActive).length ?? 0;

  const columns: Column<Employee>[] = [
    {
      key: 'name',
      header: t('employees.fullName'),
      render: (e) => <EntityLink to={`/employees/${e.id}`} name={e.fullName} sub={e.employeeCode} color="indigo" />,
    },
    {
      key: 'mobile',
      header: t('employees.mobile'),
      render: (e) => (
        <Text size="sm" className="tabular">
          <span dir="ltr">{e.mobile}</span>
        </Text>
      ),
    },
    { key: 'status', header: t('common.status'), render: (e) => <StatusBadge active={e.isActive} /> },
    {
      key: 'actions',
      header: <VisuallyHidden>{t('common.actions')}</VisuallyHidden>,
      align: 'end',
      width: 96,
      render: (employee) => (
        <Group gap={4} wrap="nowrap" justify="flex-end">
          <Tooltip label={t('employees.shifts')}>
            <ActionIcon variant="subtle" component={Link} to={`/employees/${employee.id}`} aria-label={t('employees.shifts')}>
              <IconCalendarTime size={16} />
            </ActionIcon>
          </Tooltip>
          <Tooltip label={t('common.edit')}>
            <ActionIcon variant="subtle" aria-label={t('common.edit')} onClick={() => setEditing(employee)}>
              <IconPencil size={16} />
            </ActionIcon>
          </Tooltip>
        </Group>
      ),
    },
  ];

  return (
    <>
      <PageHeader
        title={t('nav.employees')}
        subtitle={employees.data ? t('employees.subtitle', { active, total: employees.data.length }) : undefined}
      >
        <Button leftSection={<IconPlus size={16} />} onClick={() => setEditing('new')}>
          {t('common.add')}
        </Button>
      </PageHeader>
      <FilterBar search={{ value: search, onChange: setSearch, placeholder: t('employees.searchHint') }} />
      {employees.isError ? (
        <ErrorCard message={employees.error.message} onRetry={() => void employees.refetch()} />
      ) : (
        <DataTable
          columns={columns}
          rows={rows}
          rowKey={(e) => e.id}
          onRowClick={(e) => void navigate(`/employees/${e.id}`)}
          rowLabel={(e) => e.fullName}
          loading={employees.isPending}
          minWidth={600}
          empty={
            <EmptyState
              icon={<IconUsers size={28} />}
              title={t('employees.noResults')}
              action={term ? undefined : { label: t('common.add'), onClick: () => setEditing('new'), icon: <IconPlus size={16} /> }}
            />
          }
        />
      )}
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
        return null;
      }
      return await api.put<WithImpact>(`${endpoint}/${item.id}`, {
        employeeCode: values.employeeCode,
        fullName: values.fullName,
        isActive: values.isActive,
      });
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
