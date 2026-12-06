import { ActionIcon, CopyButton, Group, Text, Tooltip, type TextProps } from '@mantine/core';
import { IconCheck, IconCopy } from '@tabler/icons-react';
import type { ReactNode } from 'react';
import { useTranslation } from 'react-i18next';
import { formatMoney } from '../../lib/format';

/** A booking reference in monospace, with an optional copy button. */
export function Reference({ value, copy = false, ...props }: { value: string; copy?: boolean } & TextProps) {
  const { t } = useTranslation();
  return (
    <Group gap={4} wrap="nowrap" dir="ltr" style={{ display: 'inline-flex' }}>
      <Text ff="var(--app-mono)" fw={600} size="sm" {...props}>
        {value}
      </Text>
      {copy && (
        <CopyButton value={value} timeout={1500}>
          {({ copied, copy: doCopy }) => (
            <Tooltip label={copied ? t('common.copied') : t('common.copy')}>
              <ActionIcon size="sm" variant="subtle" color={copied ? 'green' : 'gray'} onClick={doCopy} aria-label={t('common.copy')}>
                {copied ? <IconCheck size={14} /> : <IconCopy size={14} />}
              </ActionIcon>
            </Tooltip>
          )}
        </CopyButton>
      )}
    </Group>
  );
}

/** A number plate styled like the real one (left to right, monospace, outlined). */
export function Plate({ value }: { value: string }) {
  return (
    <Text
      component="span"
      dir="ltr"
      ff="var(--app-mono)"
      fw={600}
      size="xs"
      px={6}
      py={1}
      style={{ border: '1.5px solid var(--mantine-color-default-border)', borderRadius: 6, whiteSpace: 'nowrap', display: 'inline-block' }}
    >
      {value}
    </Text>
  );
}

/** Money with aligned (tabular) digits and an optional currency. */
export function Money({ value, currency, ...props }: { value: number; currency?: ReactNode } & TextProps) {
  return (
    <Text component="span" style={{ fontVariantNumeric: 'tabular-nums', whiteSpace: 'nowrap' }} {...props}>
      {formatMoney(value)}
      {currency && <> {currency}</>}
    </Text>
  );
}
