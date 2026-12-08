// Календарные операции используют UTC, чтобы смена дня не зависела от часового пояса.
export const calendarValue = value => new Date(value + 'T12:00:00Z')

export function shiftCalendarDate(value, days) {
  if (!/^\d{4}-\d{2}-\d{2}$/.test(value) || value.startsWith('0000-')) return ''
  const date = calendarValue(value)
  date.setUTCDate(date.getUTCDate() + days)
  if (Number.isNaN(date.getTime())) return ''
  const iso = date.toISOString()
  return /^\d{4}-/.test(iso) && !iso.startsWith('0000-') ? iso.slice(0, 10) : ''
}
