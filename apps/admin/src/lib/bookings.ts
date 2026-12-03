import i18n from '../i18n';

/** Roster-change reasons (shift_cancelled, employee_unavailable, …) in the UI language. */
export function attentionReason(reason: string | null) {
  return reason ? i18n.t(`bookings.reasons.${reason}`, { defaultValue: reason }) : '';
}
