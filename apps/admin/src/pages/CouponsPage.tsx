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
  Table,
  Text,
  TextInput,
} from '@mantine/core';
import { DatePickerInput } from '@mantine/dates';
import { useForm } from '@mantine/form';
import { useDebouncedValue } from '@mantine/hooks';
import { IconPencil, IconPlus, IconSearch } from '@tabler/icons-react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import dayjs from 'dayjs';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { api, query } from '../api/client';
import type { Coupon, CouponBody, DiscountType } from '../api/types';
import { PageHeader, QueryState, StatusBadge } from '../components/common';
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

  return (
    <>
      <PageHeader title={t('navEngagement.coupons')}>
        <Button leftSection={<IconPlus size={16} />} onClick={() => setEditing('new')}>
          {t('coupons.new')}
        </Button>
      </PageHeader>
      <TextInput
        leftSection={<IconSearch size={16} />}
        placeholder={t('common.search')}
        value={search}
        onChange={(e) => setSearch(e.currentTarget.value)}
        mb="md"
        maw={320}
      />
      <QueryState query={coupons} isEmpty={(d) => d.length === 0}>
        {(data) => (
          <Table.ScrollContainer minWidth={800}>
            <Table striped highlightOnHover withTableBorder>
              <Table.Thead>
                <Table.Tr>
                  <Table.Th>{t('coupons.code')}</Table.Th>
                  <Table.Th>{t('coupons.discount')}</Table.Th>
                  <Table.Th>{t('coupons.rules')}</Table.Th>
                  <Table.Th>{t('coupons.validity')}</Table.Th>
                  <Table.Th>{t('coupons.used')}</Table.Th>
                  <Table.Th>{t('common.status')}</Table.Th>
                  <Table.Th />
                </Table.Tr>
              </Table.Thead>
              <Table.Tbody>
                {data.map((c) => (
                  <Table.Tr key={c.id}>
                    <Table.Td>
                      <Text ff="monospace" fw={600}>
                        {c.code}
                      </Text>
                      {c.description && (
                        <Text size="xs" c="dimmed">
                          {c.description[lang]}
                        </Text>
                      )}
                    </Table.Td>
                    <Table.Td>{discount(c)}</Table.Td>
                    <Table.Td>
                      <Stack gap={2}>
                        {c.minSubtotal != null && (
                          <Text size="xs">
                            {t('coupons.minSubtotal')}: {formatMoney(c.minSubtotal)}
                          </Text>
                        )}
                        {c.maxPerCustomer != null && (
                          <Text size="xs">
                            {t('coupons.maxPerCustomer')}: {c.maxPerCustomer}
                          </Text>
                        )}
                        {c.firstBookingOnly && (
                          <Badge size="xs" variant="light">
                            {t('coupons.firstBookingOnly')}
                          </Badge>
                        )}
                      </Stack>
                    </Table.Td>
                    <Table.Td>{validity(c)}</Table.Td>
                    <Table.Td>
                      {c.redemptions}
                      {c.maxRedemptions != null && ` / ${c.maxRedemptions}`}
                    </Table.Td>
                    <Table.Td>
                      <StatusBadge active={c.isActive} />
                    </Table.Td>
                    <Table.Td>
                      <ActionIcon variant="subtle" aria-label={t('common.edit')} onClick={() => setEditing(c)}>
                        <IconPencil size={16} />
                      </ActionIcon>
                    </Table.Td>
                  </Table.Tr>
                ))}
              </Table.Tbody>
            </Table>
          </Table.ScrollContainer>
        )}
      </QueryState>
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
    value ? inBusinessTime(value).subtract(end ? 1 : 0, 'minute').format('YYYY-MM-DD') : null;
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
            {percentage && <NumberInput label={t('coupons.maxDiscount')} min={0} decimalScale={3} {...form.getInputProps('maxDiscount')} />}
            <NumberInput label={t('coupons.minSubtotal')} min={0} decimalScale={3} {...form.getInputProps('minSubtotal')} />
          </SimpleGrid>
          <Divider />
          <DatePickerInput type="range" label={t('coupons.validity')} clearable allowSingleDateInRange {...form.getInputProps('validity')} />
          <SimpleGrid cols={{ base: 1, sm: 2 }}>
            <NumberInput label={t('coupons.maxRedemptions')} min={1} allowDecimal={false} {...form.getInputProps('maxRedemptions')} />
            <NumberInput label={t('coupons.maxPerCustomer')} min={1} allowDecimal={false} {...form.getInputProps('maxPerCustomer')} />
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
