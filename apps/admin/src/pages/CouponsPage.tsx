import {
  ActionIcon,
  Badge,
  Button,
  Divider,
  Group,
  Modal,
  NumberInput,
  SegmentedControl,
  SimpleGrid,
  Stack,
  Switch,
  Text,
  TextInput,
  Progress,
  Tooltip,
  VisuallyHidden,
} from '@mantine/core';
import { DatePickerInput } from '@mantine/dates';
import { useForm } from '@mantine/form';
import { useDebouncedValue } from '@mantine/hooks';
import { IconPencil, IconPlus, IconTicket, IconTicketOff } from '@tabler/icons-react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import dayjs from 'dayjs';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { api, query } from '../api/client';
import type { Coupon, CouponBody, DiscountType } from '../api/types';
import { StatusBadge } from '../components/common';
import { DataTable, EmptyState, ErrorCard, FilterBar, PageHeader, type Column } from '../components/ui';
import { notifyError, notifySaved } from '../lib/feedback';
import { businessIso, formatMoney, inBusinessTime } from '../lib/format';

const endpoint = '/admin/coupons';

export function CouponsPage() {
  const { t, i18n } = useTranslation();
  const [search, setSearch] = useState('');
  const [debounced] = useDebouncedValue(search, 300);
  const url = `${endpoint}${query({ search: debounced })}`;
  const coupons = useQuery({ queryKey: [endpoint, url], queryFn: () => api.get<Coupon[]>(url) });
  const [editing, setEditing] = useState<Coupon | 'new' | null>(null);
  const lang = i18n.language === 'ar' ? 'ar' : 'en';

  const discount = (c: Coupon) =>
    c.discountType === 'Percentage'
      ? `${c.value}%${c.maxDiscount ? ` (≤ ${formatMoney(c.maxDiscount)} ${t('common.jod')})` : ''}`
      : `${formatMoney(c.value)} ${t('common.jod')}`;
  const validity = (c: Coupon) =>
    !c.validFrom && !c.validTo
      ? t('coupons.always')
      : `${c.validFrom ? inBusinessTime(c.validFrom).format('D MMM YYYY') : '…'} – ${
          c.validTo ? inBusinessTime(c.validTo).subtract(1, 'minute').format('D MMM YYYY') : '…'
        }`;

  const now = dayjs();
  const state = (c: Coupon): { label: string; color: string } | null =>
    c.validTo && dayjs(c.validTo).isBefore(now)
      ? { label: t('coupons.expired'), color: 'gray' }
      : c.validFrom && dayjs(c.validFrom).isAfter(now)
        ? { label: t('coupons.scheduled'), color: 'blue' }
        : c.maxRedemptions != null && c.redemptions >= c.maxRedemptions
          ? { label: t('coupons.usedUp'), color: 'orange' }
          : null;

  const columns: Column<Coupon>[] = [
    {
      key: 'code',
      header: t('coupons.code'),
      render: (c) => (
        <Stack gap={2}>
          <Group gap={6} wrap="nowrap">
            <IconTicket size={16} color="var(--mantine-primary-color-filled)" aria-hidden style={{ flex: 'none' }} />
            <Text ff="var(--app-mono)" fw={700} size="sm" dir="ltr">
              {c.code}
            </Text>
          </Group>
          {c.description && (
            <Text size="xs" c="dimmed" lineClamp={1}>
              {c.description[lang]}
            </Text>
          )}
        </Stack>
      ),
    },
    {
      key: 'discount',
      header: t('coupons.discount'),
      nowrap: true,
      render: (c) => (
        <Badge variant="light" color={c.discountType === 'Percentage' ? 'grape' : 'teal'} size="lg" radius="sm" tt="none">
          {discount(c)}
        </Badge>
      ),
    },
    {
      key: 'rules',
      header: t('coupons.rules'),
      render: (c) => {
        const rules = [
          c.minSubtotal != null && `${t('coupons.minSubtotal')}: ${formatMoney(c.minSubtotal)}`,
          c.maxPerCustomer != null && `${t('coupons.maxPerCustomer')}: ${c.maxPerCustomer}`,
        ].filter(Boolean);
        return rules.length === 0 && !c.firstBookingOnly ? (
          <Text size="xs" c="dimmed">
            —
          </Text>
        ) : (
          <Stack gap={2} align="flex-start">
            {rules.map((r) => (
              <Text key={r as string} size="xs">
                {r}
              </Text>
            ))}
            {c.firstBookingOnly && (
              <Badge size="xs" variant="light">
                {t('coupons.firstBookingOnly')}
              </Badge>
            )}
          </Stack>
        );
      },
    },
    {
      key: 'validity',
      header: t('coupons.validity'),
      render: (c) => {
        const s = state(c);
        return (
          <Stack gap={2} align="flex-start">
            <Text size="sm">{validity(c)}</Text>
            {s && (
              <Badge size="xs" color={s.color} variant="light">
                {s.label}
              </Badge>
            )}
          </Stack>
        );
      },
    },
    {
      key: 'used',
      header: t('coupons.used'),
      width: 170,
      render: (c) =>
        c.maxRedemptions != null ? (
          <Stack gap={4}>
            <Text size="sm" fw={600} className="tabular">
              {c.redemptions} / {c.maxRedemptions}
            </Text>
            <Progress
              value={Math.min(100, (c.redemptions / Math.max(c.maxRedemptions, 1)) * 100)}
              color={c.redemptions >= c.maxRedemptions ? 'orange' : 'teal'}
              size="sm"
              aria-hidden
            />
          </Stack>
        ) : (
          <Text size="sm" fw={600} className="tabular">
            {c.redemptions}{' '}
            <Text span size="xs" c="dimmed" fw={400}>
              ({t('coupons.unlimited')})
            </Text>
          </Text>
        ),
    },
    { key: 'status', header: t('common.status'), width: 120, render: (c) => <StatusBadge active={c.isActive} /> },
    {
      key: 'edit',
      header: <VisuallyHidden>{t('common.actions')}</VisuallyHidden>,
      align: 'end',
      width: 64,
      render: (c) => (
        <Tooltip label={t('common.edit')}>
          <ActionIcon variant="subtle" aria-label={`${t('common.edit')}: ${c.code}`} onClick={() => setEditing(c)}>
            <IconPencil size={16} />
          </ActionIcon>
        </Tooltip>
      ),
    },
  ];

  return (
    <>
      <PageHeader title={t('navEngagement.coupons')} subtitle={t('coupons.subtitle')}>
        <Button leftSection={<IconPlus size={16} />} onClick={() => setEditing('new')}>
          {t('coupons.new')}
        </Button>
      </PageHeader>
      <FilterBar search={{ value: search, onChange: setSearch, placeholder: t('coupons.searchHint') }} />
      {coupons.isError ? (
        <ErrorCard message={coupons.error.message} onRetry={() => void coupons.refetch()} />
      ) : (
        <DataTable
          columns={columns}
          rows={coupons.data}
          rowKey={(c) => c.id}
          onRowClick={setEditing}
          rowLabel={(c) => `${t('common.edit')}: ${c.code}`}
          rowStyle={(c) => (c.isActive && !state(c) ? undefined : { opacity: 0.7 })}
          loading={coupons.isPending}
          minWidth={980}
          empty={
            <EmptyState
              icon={<IconTicketOff size={28} />}
              title={t('coupons.none')}
              action={
                search ? undefined : { label: t('coupons.new'), onClick: () => setEditing('new'), icon: <IconPlus size={16} /> }
              }
            />
          }
        />
      )}
      {editing && <CouponForm coupon={editing === 'new' ? null : editing} onClose={() => setEditing(null)} />}
    </>
  );
}

interface Values {
  code: string;
  descriptionEn: string;
  descriptionAr: string;
  discountType: DiscountType;
  value: number | string;
  maxDiscount: number | string;
  minSubtotal: number | string;
  validity: [string | null, string | null];
  maxRedemptions: number | string;
  maxPerCustomer: number | string;
  firstBookingOnly: boolean;
  isActive: boolean;
}

const numberOrNull = (v: number | string) => (v === '' || v === null ? null : Number(v));

function CouponForm({ coupon, onClose }: { coupon: Coupon | null; onClose: () => void }) {
  const { t } = useTranslation();
  const queryClient = useQueryClient();
  // Validity is chosen as whole days in business time: from the start of the first day to the end of the last.
  const toDay = (value: string | null, end: boolean) =>
    value
      ? inBusinessTime(value)
          .subtract(end ? 1 : 0, 'minute')
          .format('YYYY-MM-DD')
      : null;
  const form = useForm<Values>({
    initialValues: {
      code: coupon?.code ?? '',
      descriptionEn: coupon?.description?.en ?? '',
      descriptionAr: coupon?.description?.ar ?? '',
      discountType: coupon?.discountType ?? 'Percentage',
      value: coupon?.value ?? '',
      maxDiscount: coupon?.maxDiscount ?? '',
      minSubtotal: coupon?.minSubtotal ?? '',
      validity: [toDay(coupon?.validFrom ?? null, false), toDay(coupon?.validTo ?? null, true)],
      maxRedemptions: coupon?.maxRedemptions ?? '',
      maxPerCustomer: coupon?.maxPerCustomer ?? '',
      firstBookingOnly: coupon?.firstBookingOnly ?? false,
      isActive: coupon?.isActive ?? true,
    },
  });

  const save = useMutation({
    mutationFn: (v: Values) => {
      const en = v.descriptionEn.trim();
      const ar = v.descriptionAr.trim();
      const [from, to] = v.validity;
      const body: CouponBody = {
        description: en || ar ? { en: en || ar, ar: ar || en } : null,
        discountType: v.discountType,
        value: Number(v.value),
        maxDiscount: v.discountType === 'Percentage' ? numberOrNull(v.maxDiscount) : null,
        minSubtotal: numberOrNull(v.minSubtotal),
        validFrom: from ? businessIso(from, '00:00') : null,
        validTo: to ? businessIso(dayjs(to).add(1, 'day').format('YYYY-MM-DD'), '00:00') : null,
        maxRedemptions: numberOrNull(v.maxRedemptions),
        maxPerCustomer: numberOrNull(v.maxPerCustomer),
        firstBookingOnly: v.firstBookingOnly,
        isActive: v.isActive,
      };
      return coupon ? api.put(`${endpoint}/${coupon.id}`, body) : api.post(endpoint, { code: v.code, coupon: body });
    },
    onSuccess: async () => {
      await queryClient.invalidateQueries({ queryKey: [endpoint] });
      notifySaved();
      onClose();
    },
    onError: notifyError,
  });

  const percentage = form.values.discountType === 'Percentage';

  return (
    <Modal opened onClose={onClose} title={coupon ? t('coupons.edit', { code: coupon.code }) : t('coupons.new')} size="lg">
      <form onSubmit={form.onSubmit((values) => save.mutate(values))}>
        <Stack>
          <TextInput
            label={t('coupons.code')}
            description={t('coupons.codeHint')}
            dir="ltr"
            required
            disabled={!!coupon}
            styles={{ input: { textTransform: 'uppercase', fontFamily: 'monospace' } }}
            {...form.getInputProps('code')}
          />
          <SimpleGrid cols={{ base: 1, sm: 2 }}>
            <TextInput label={t('coupons.descriptionAr')} dir="rtl" {...form.getInputProps('descriptionAr')} />
            <TextInput label={t('coupons.descriptionEn')} dir="ltr" {...form.getInputProps('descriptionEn')} />
          </SimpleGrid>
          <Divider />
          <SegmentedControl
            data={[
              { value: 'Percentage', label: t('coupons.percentage') },
              { value: 'FixedAmount', label: t('coupons.fixed') },
            ]}
            {...form.getInputProps('discountType')}
          />
          <SimpleGrid cols={{ base: 1, sm: 2 }}>
            <NumberInput
              label={t('coupons.value')}
              required
              min={0}
              max={percentage ? 100 : undefined}
              decimalScale={percentage ? 2 : 3}
              suffix={percentage ? '%' : undefined}
              {...form.getInputProps('value')}
            />
            {percentage && (
              <NumberInput label={t('coupons.maxDiscount')} min={0} decimalScale={3} {...form.getInputProps('maxDiscount')} />
            )}
            <NumberInput label={t('coupons.minSubtotal')} min={0} decimalScale={3} {...form.getInputProps('minSubtotal')} />
          </SimpleGrid>
          <Divider />
          <DatePickerInput
            type="range"
            label={t('coupons.validity')}
            clearable
            allowSingleDateInRange
            {...form.getInputProps('validity')}
          />
          <SimpleGrid cols={{ base: 1, sm: 2 }}>
            <NumberInput
              label={t('coupons.maxRedemptions')}
              min={1}
              allowDecimal={false}
              {...form.getInputProps('maxRedemptions')}
            />
            <NumberInput
              label={t('coupons.maxPerCustomer')}
              min={1}
              allowDecimal={false}
              {...form.getInputProps('maxPerCustomer')}
            />
          </SimpleGrid>
          <Group>
            <Switch label={t('coupons.firstBookingOnly')} {...form.getInputProps('firstBookingOnly', { type: 'checkbox' })} />
            <Switch label={t('common.active')} {...form.getInputProps('isActive', { type: 'checkbox' })} />
          </Group>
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
