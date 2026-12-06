import {
  ActionIcon,
  Box,
  Button,
  Grid,
  Group,
  Modal,
  Paper,
  SimpleGrid,
  Stack,
  Switch,
  Text,
  TextInput,
  ThemeIcon,
  Tooltip,
  UnstyledButton,
  useMantineTheme,
} from '@mantine/core';
import { useForm } from '@mantine/form';
import {
  IconArrowBackUp,
  IconEraser,
  IconMapOff,
  IconMapPin,
  IconPencil,
  IconPlus,
  IconPolygon,
  IconRuler2,
} from '@tabler/icons-react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { api } from '../api/client';
import type { ServiceArea, ServiceAreaBody } from '../api/types';
import { AreaShapes, BaseMap, FocusOn, PolygonEditor } from '../components/AreaMap';
import { StatusBadge } from '../components/common';
import { EmptyState, ErrorCard, LoadingSkeleton, PageHeader, StatCard } from '../components/ui';
import { notifyError, notifySaved } from '../lib/feedback';
import { formatDate, useLocalName } from '../lib/format';
import { areaKm2 } from '../lib/geo';

const endpoint = '/admin/service-areas';

export function ServiceAreasPage() {
  const { t } = useTranslation();
  const localName = useLocalName();
  const theme = useMantineTheme();
  const areas = useQuery({ queryKey: [endpoint], queryFn: () => api.get<ServiceArea[]>(endpoint) });
  const [editing, setEditing] = useState<ServiceArea | 'new' | null>(null);
  const [selectedId, setSelectedId] = useState<string | null>(null);
  const data = areas.data ?? [];
  const selected = data.find((a) => a.id === selectedId);
  const active = data.filter((a) => a.isActive);
  const totalKm2 = active.reduce((sum, a) => sum + areaKm2(a.boundary), 0);
  const focus = selected
    ? selected.boundary
    : active.length > 0
      ? active.flatMap((a) => a.boundary)
      : data.flatMap((a) => a.boundary);

  return (
    <>
      <PageHeader title={t('nav.coverage')} subtitle={t('areas.subtitle')}>
        <Button leftSection={<IconPlus size={16} />} onClick={() => setEditing('new')}>
          {t('common.add')}
        </Button>
      </PageHeader>
      {areas.isError ? (
        <ErrorCard message={areas.error.message} onRetry={() => void areas.refetch()} />
      ) : !areas.data ? (
        <LoadingSkeleton kind="cards" />
      ) : (
        <Grid gap="md">
          <Grid.Col span={{ base: 12, md: 5, lg: 4 }}>
            <Stack gap="md">
              <SimpleGrid cols={2} spacing="md">
                <StatCard
                  label={t('areas.activeAreas')}
                  value={`${active.length} / ${data.length}`}
                  icon={<IconMapPin size={20} />}
                  color="green"
                />
                <StatCard
                  label={t('areas.coverage')}
                  value={
                    <>
                      {totalKm2.toFixed(1)}{' '}
                      <Text span c="dimmed" fz="md" fw={500}>
                        {t('areas.km2')}
                      </Text>
                    </>
                  }
                  icon={<IconRuler2 size={20} />}
                  hint={t('areas.coverageHint')}
                />
              </SimpleGrid>
              {data.length === 0 ? (
                <EmptyState
                  icon={<IconMapOff size={28} />}
                  title={t('areas.none')}
                  hint={t('areas.noneHint')}
                  action={{ label: t('common.add'), onClick: () => setEditing('new'), icon: <IconPlus size={16} /> }}
                />
              ) : (
                <Stack gap="xs" role="list" aria-label={t('nav.coverage')}>
                  {data.map((area) => {
                    const isSelected = area.id === selectedId;
                    return (
                      <Paper
                        key={area.id}
                        role="listitem"
                        withBorder
                        radius="md"
                        p="sm"
                        className="hoverable"
                        style={{
                          borderColor: isSelected ? 'var(--mantine-primary-color-filled)' : undefined,
                          boxShadow: isSelected ? '0 0 0 1px var(--mantine-primary-color-filled)' : undefined,
                        }}
                      >
                        <Group justify="space-between" wrap="nowrap" gap="sm">
                          <UnstyledButton
                            onClick={() => setSelectedId(isSelected ? null : area.id)}
                            aria-pressed={isSelected}
                            style={{ flex: 1, minWidth: 0 }}
                          >
                            <Group gap="sm" wrap="nowrap">
                              <ThemeIcon variant="light" color={area.isActive ? 'green' : 'gray'} radius="md" size={36}>
                                <IconPolygon size={18} />
                              </ThemeIcon>
                              <div style={{ minWidth: 0 }}>
                                <Group gap={6} wrap="nowrap">
                                  <Text fw={600} truncate>
                                    {localName(area)}
                                  </Text>
                                  <StatusBadge active={area.isActive} />
                                </Group>
                                <Text size="xs" c="dimmed">
                                  {areaKm2(area.boundary).toFixed(1)} {t('areas.km2')} ·{' '}
                                  {t('areas.points', { count: area.boundary.length })} · {t('areas.updated')}{' '}
                                  {formatDate(area.updatedAt)}
                                </Text>
                              </div>
                            </Group>
                          </UnstyledButton>
                          <Tooltip label={t('common.edit')}>
                            <ActionIcon
                              variant="subtle"
                              aria-label={`${t('common.edit')}: ${localName(area)}`}
                              onClick={() => setEditing(area)}
                            >
                              <IconPencil size={16} />
                            </ActionIcon>
                          </Tooltip>
                        </Group>
                      </Paper>
                    );
                  })}
                </Stack>
              )}
            </Stack>
          </Grid.Col>
          <Grid.Col span={{ base: 12, md: 7, lg: 8 }}>
            <Box pos="sticky" top="calc(var(--app-shell-header-height, 60px) + var(--mantine-spacing-md))">
              <BaseMap height="max(420px, calc(100vh - 230px))">
                <FocusOn points={focus} focusKey={selectedId ?? `all-${data.length}`} />
                <AreaShapes
                  areas={data}
                  label={localName}
                  selectedId={selectedId}
                  selectedColor={theme.colors[theme.primaryColor][6]}
                  onSelect={(a) => setSelectedId(a.id === selectedId ? null : a.id)}
                />
              </BaseMap>
              <Group gap="lg" mt="xs" justify="space-between">
                <Group gap="lg">
                  <Legend color="#2f9e44" label={t('common.active')} />
                  <Legend color="#868e96" label={t('common.inactive')} dashed />
                  {selected && <Legend color={theme.colors[theme.primaryColor][6]} label={localName(selected)} />}
                </Group>
                <Text size="xs" c="dimmed">
                  {t('areas.mapHint')}
                </Text>
              </Group>
            </Box>
          </Grid.Col>
        </Grid>
      )}
      {editing && (
        <AreaForm
          item={editing === 'new' ? null : editing}
          others={(areas.data ?? []).filter((a) => editing === 'new' || a.id !== editing.id)}
          onClose={() => setEditing(null)}
        />
      )}
    </>
  );
}

function Legend({ color, label, dashed = false }: { color: string; label: string; dashed?: boolean }) {
  return (
    <Group gap={6} wrap="nowrap">
      <Box
        w={16}
        h={10}
        style={{ border: `2px ${dashed ? 'dashed' : 'solid'} ${color}`, background: `${color}33`, borderRadius: 2 }}
        aria-hidden
      />
      <Text size="xs">{label}</Text>
    </Group>
  );
}

function AreaForm({ item, others, onClose }: { item: ServiceArea | null; others: ServiceArea[]; onClose: () => void }) {
  const { t } = useTranslation();
  const localName = useLocalName();
  const queryClient = useQueryClient();
  const form = useForm<ServiceAreaBody>({
    initialValues: {
      nameEn: item?.nameEn ?? '',
      nameAr: item?.nameAr ?? '',
      boundary: item?.boundary ?? [],
      isActive: item?.isActive ?? true,
    },
  });

  const save = useMutation({
    mutationFn: (values: ServiceAreaBody) => (item ? api.put(`${endpoint}/${item.id}`, values) : api.post(endpoint, values)),
    onSuccess: async () => {
      await queryClient.invalidateQueries({ queryKey: [endpoint] });
      notifySaved();
      onClose();
    },
    onError: notifyError,
  });

  const boundary = form.values.boundary;

  return (
    <Modal opened onClose={onClose} title={item ? t('areas.editTitle') : t('areas.newTitle')} size="80rem">
      <form onSubmit={form.onSubmit((values) => save.mutate(values))}>
        <Stack>
          <SimpleGrid cols={{ base: 1, sm: 2 }}>
            <TextInput label={t('common.nameAr')} dir="rtl" required {...form.getInputProps('nameAr')} />
            <TextInput label={t('common.nameEn')} dir="ltr" required {...form.getInputProps('nameEn')} />
          </SimpleGrid>
          <Group justify="space-between">
            <Text size="sm" c="dimmed">
              {t('areas.drawHint')} {others.length > 0 && t('areas.otherAreas')}
            </Text>
            <Group gap="xs">
              <Text size="sm">{t('areas.points', { count: boundary.length })}</Text>
              <Button
                size="xs"
                variant="default"
                leftSection={<IconArrowBackUp size={14} />}
                disabled={boundary.length === 0}
                onClick={() => form.setFieldValue('boundary', boundary.slice(0, -1))}
              >
                {t('areas.undo')}
              </Button>
              <Button
                size="xs"
                variant="default"
                color="red"
                leftSection={<IconEraser size={14} />}
                disabled={boundary.length === 0}
                onClick={() => form.setFieldValue('boundary', [])}
              >
                {t('areas.clear')}
              </Button>
            </Group>
          </Group>
          <PolygonEditor
            value={boundary}
            onChange={(points) => form.setFieldValue('boundary', points)}
            others={others}
            label={localName}
          />
          <Group justify="space-between">
            <Switch label={t('common.active')} {...form.getInputProps('isActive', { type: 'checkbox' })} />
            <Group>
              <Button variant="default" onClick={onClose}>
                {t('common.cancel')}
              </Button>
              <Button type="submit" loading={save.isPending} disabled={boundary.length < 3}>
                {t('common.save')}
              </Button>
            </Group>
          </Group>
        </Stack>
      </form>
    </Modal>
  );
}
