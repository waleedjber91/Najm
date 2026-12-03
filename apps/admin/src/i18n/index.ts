import i18n from 'i18next';
import { initReactI18next } from 'react-i18next';
import dayjs from 'dayjs';
import 'dayjs/locale/ar';
import utc from 'dayjs/plugin/utc';
import timezone from 'dayjs/plugin/timezone';
import customParseFormat from 'dayjs/plugin/customParseFormat';
import { setApiLanguage } from '../api/client';
import ar from './ar';
import en from './en';

dayjs.extend(utc);
dayjs.extend(timezone);
dayjs.extend(customParseFormat);

export type Language = 'ar' | 'en';

const storageKey = 'admin.language';
const initial: Language = localStorage.getItem(storageKey) === 'en' ? 'en' : 'ar';

void i18n.use(initReactI18next).init({
  resources: { en: { translation: en }, ar: { translation: ar } },
  lng: initial,
  fallbackLng: 'en',
  interpolation: { escapeValue: false },
});

function apply(language: Language) {
  document.documentElement.lang = language;
  document.documentElement.dir = language === 'ar' ? 'rtl' : 'ltr';
  dayjs.locale(language);
  setApiLanguage(language);
}

apply(initial);

export function changeLanguage(language: Language) {
  localStorage.setItem(storageKey, language);
  apply(language);
  void i18n.changeLanguage(language);
}

export function currentLanguage(): Language {
  return i18n.language === 'en' ? 'en' : 'ar';
}

export default i18n;
