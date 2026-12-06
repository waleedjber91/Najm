import dayjs, { type Dayjs } from 'dayjs';
import { useTranslation } from 'react-i18next';
import type { Bilingual } from '../api/types';
import { businessTimeZone } from '../config/brand';

/** Name in the current UI language, falling back to the other one. */
export function useLocalName() {
  const { i18n } = useTranslation();
  return (item: Bilingual | undefined | null) =>
    !item ? '' : i18n.language === 'ar' ? item.nameAr || item.nameEn : item.nameEn || item.nameAr;
}

/** Any instant shown in business local time (Amman), whatever the browser's time zone. */
export function inBusinessTime(value: string | Date | Dayjs): Dayjs {
  return dayjs(value).tz(businessTimeZone);
}

export function formatDateTime(value: string) {
  return inBusinessTime(value).format('ddd D MMM YYYY, HH:mm');
}

export function formatTime(value: string) {
  return inBusinessTime(value).format('HH:mm');
}

export function formatDate(value: string) {
  return dayjs(value).format('ddd D MMM YYYY');
}

/** ISO date-time with the business offset for a local date ("YYYY-MM-DD") and time ("HH:mm"). */
export function businessIso(date: string, time: string): string {
  return dayjs.tz(`${date} ${time}`, 'YYYY-MM-DD HH:mm', businessTimeZone).format();
}

/** Today's date in the business time zone, "YYYY-MM-DD". */
export function businessToday(): string {
  return dayjs().tz(businessTimeZone).format('YYYY-MM-DD');
}

export function formatMoney(value: number) {
  return value.toFixed(3);
}

/** First letter of a name for an avatar ("?" when there is no name). */
export function initialOf(name: string | null | undefined): string {
  const trimmed = name?.trim();
  return trimmed ? Array.from(trimmed)[0].toUpperCase() : '?';
}
