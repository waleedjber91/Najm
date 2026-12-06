import {
  ActionIcon,
  Badge,
  Button,
  Grid,
  Group,
  NavLink,
  ScrollArea,
  Select,
  Text,
  Tooltip,
  VisuallyHidden,
} from '@mantine/core';
import { useMediaQuery } from '@mantine/hooks';
import { IconCar, IconPencil, IconPlus } from '@tabler/icons-react';
import { useQuery } from '@tanstack/react-query';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { api, query } from '../api/client';
import type { Lookup, VehicleModel } from '../api/types';
import { StatusBadge } from '../components/common';
import { DataTable, EmptyState, ErrorCard, LoadingSkeleton, PageHeader, SectionCard, type Column } from '../components/ui';
import { useLocalName } from '../lib/format';
import { LogoThumb, LookupForm } from './LookupPage';

export function VehicleModelsPage() {
  const { t } = useTranslation();
  const localName = useLocalName();
  const wide = useMediaQuery('(min-width: 62em)');
  const makes = useQuery({ queryKey: ['/admin/vehicle-makes'], queryFn: () => api.get<Lookup[]>('/admin/vehicle-makes') });
  const [makeId, setMakeId] = useState<string | null>(null);
  const models = useQuery({
    queryKey: ['/admin/vehicle-models', makeId],
    queryFn: () => api.get<VehicleModel[]>(`/admin/vehicle-models${query({ makeId })}`),
    enabled: !!makeId,
  });
  const [editing, setEditing] = useState<VehicleModel | 'new' | null>(null);
  const make = makes.data?.find((m) => m.id === makeId);

  const columns: Column<VehicleModel>[] = [
    {
      key: 'nameAr',
      header: t('common.nameAr'),
      render: (item) => (
        <Text size="sm" fw={500} dir="rtl">
          {item.nameAr}
        </Text>
      ),
    },
    {
      key: 'nameEn',
      header: t('common.nameEn'),
      render: (item) => (
        <Text size="sm" dir="ltr">
          {item.nameEn}
        </Text>
      ),
    },
    { key: 'sort', header: t('common.sortOrder'), align: 'end', width: 110, render: (item) => item.sortOrder },
    { key: 'status', header: t('common.status'), width: 130, render: (item) => <StatusBadge active={item.isActive} /> },
    {
      key: 'edit',
      header: <VisuallyHidden>{t('common.actions')}</VisuallyHidden>,
      align: 'end',
      width: 64,
      render: (item) => (
        <Tooltip label={t('common.edit')}>
          <ActionIcon variant="subtle" aria-label={`${t('common.edit')}: ${item.nameEn}`} onClick={() => setEditing(item)}>
            <IconPencil size={16} />
          </ActionIcon>
        </Tooltip>
      ),
    },
  ];

  const makeList = makes.isError ? (
    <ErrorCard message={makes.error.message} onRetry={() => void makes.refetch()} />
  ) : !makes.data ? (
    <LoadingSkeleton kind="lines" />
  ) : wide ? (
    <SectionCard title={t('models.makes')} icon={<IconCar size={18} />} p={0}>
      <ScrollArea.Autosize mah="calc(100vh - 260px)">
        {makes.data.map((m) => (
          <NavLink
            key={m.id}
            active={m.id === makeId}
            onClick={() => setMakeId(m.id)}
            label={localName(m)}
            leftSection={<LogoThumb url={m.logoUrl} size={32} />}
            rightSection={
              !m.isActive && (
                <Badge size="xs" color="gray">
                  {t('common.inactive')}
                </Badge>
              )
            }
            style={{ borderRadius: 'var(--mantine-radius-md)' }}
          />
        ))}
      </ScrollArea.Autosize>
    </SectionCard>
  ) : (
    <Select
      label={t('models.make')}
      placeholder={t('models.make')}
      data={makes.data.map((m) => ({ value: m.id, label: localName(m) }))}
      value={makeId}
      onChange={setMakeId}
      searchable
      leftSection={make ? <LogoThumb url={make.logoUrl} size={22} /> : undefined}
      mb="md"
    />
  );

  return (
    <>
      <PageHeader title={t('nav.models')} subtitle={t('models.subtitle')}>
        <Button leftSection={<IconPlus size={16} />} disabled={!makeId} onClick={() => setEditing('new')}>
          {t('common.add')}
        </Button>
      </PageHeader>

      <Grid gap="md">
        <Grid.Col span={{ base: 12, md: 4, xl: 3 }}>{makeList}</Grid.Col>
        <Grid.Col span={{ base: 12, md: 8, xl: 9 }}>
          {!makeId ? (
            <EmptyState icon={<IconCar size={28} />} title={t('models.selectMake')} />
          ) : models.isError ? (
            <ErrorCard message={models.error.message} onRetry={() => void models.refetch()} />
          ) : (
            <DataTable
              columns={columns}
              rows={models.data}
              rowKey={(item) => item.id}
              onRowClick={setEditing}
              rowLabel={(item) => `${t('common.edit')}: ${item.nameEn}`}
              rowStyle={(item) => (item.isActive ? undefined : { opacity: 0.65 })}
              loading={models.isPending}
              minWidth={520}
              toolbar={
                make && (
                  <Group gap="sm">
                    <LogoThumb url={make.logoUrl} size={28} />
                    <Text fw={600}>{t('models.modelsOf', { make: localName(make) })}</Text>
                    {models.data && (
                      <Text size="sm" c="dimmed">
                        · {t('lookups.count', { count: models.data.length })}
                      </Text>
                    )}
                  </Group>
                )
              }
              empty={
                <EmptyState
                  title={t('models.noModels')}
                  action={{ label: t('common.add'), onClick: () => setEditing('new'), icon: <IconPlus size={16} /> }}
                />
              }
            />
          )}
        </Grid.Col>
      </Grid>

      {editing && makeId && (
        <LookupForm
          endpoint="/admin/vehicle-models"
          item={editing === 'new' ? null : editing}
          extra={{ makeId }}
          invalidate={['/admin/vehicle-models']}
          onClose={() => setEditing(null)}
        />
      )}
    </>
  );
}
