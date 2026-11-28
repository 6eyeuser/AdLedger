export const DEMO_TODAY = import.meta.env.VITE_DEMO_TODAY ?? '2026-11-28'

export type RangePreset = '7' | '30' | '90' | 'custom'

export const RANGE_PRESETS: { value: RangePreset; label: string }[] = [
  { value: '7', label: '7 days' },
  { value: '30', label: '30 days' },
  { value: '90', label: '90 days' },
  { value: 'custom', label: 'Custom' },
]

export function addDays(iso: string, days: number): string {
  const date = new Date(`${iso}T00:00:00.000Z`)
  date.setUTCDate(date.getUTCDate() + days)
  return date.toISOString().slice(0, 10)
}

export function isIsoDate(value: unknown): value is string {
  return typeof value === 'string' && /^\d{4}-\d{2}-\d{2}$/.test(value) && !Number.isNaN(Date.parse(`${value}T00:00:00Z`))
}

export function dayCount(from: string, to: string): number {
  const start = Date.parse(`${from}T00:00:00Z`)
  const end = Date.parse(`${to}T00:00:00Z`)
  return Math.floor((end - start) / 86_400_000) + 1
}

/** Each calendar day in the range, inclusive. */
export function eachDay(from: string, to: string): string[] {
  const days: string[] = []
  const total = dayCount(from, to)
  for (let i = 0; i < total; i += 1) days.push(addDays(from, i))
  return days
}

/** The equal-length period immediately before `from`. */
export function previousPeriod(from: string, to: string): { from: string; to: string } {
  const length = dayCount(from, to)
  const prevTo = addDays(from, -1)
  return { from: addDays(prevTo, -(length - 1)), to: prevTo }
}

export function rangeForPreset(preset: Exclude<RangePreset, 'custom'>, today = DEMO_TODAY): { from: string; to: string } {
  const days = Number(preset)
  return { from: addDays(today, -(days - 1)), to: today }
}

export function presetForRange(from: string, to: string, today = DEMO_TODAY): RangePreset {
  if (to !== today) return 'custom'
  const length = dayCount(from, to)
  if (length === 7) return '7'
  if (length === 30) return '30'
  if (length === 90) return '90'
  return 'custom'
}

export interface ReportFilters {
  from: string
  to: string
  publisher: '' | 'google' | 'meta'
}

export function defaultFilters(today = DEMO_TODAY): ReportFilters {
  const { from, to } = rangeForPreset('30', today)
  return { from, to, publisher: '' }
}

/** Validates URL filters; anything invalid falls back to the default 30 days. */
export function resolveFilters(query: Record<string, unknown>, today = DEMO_TODAY): ReportFilters {
  const fallback = defaultFilters(today)
  const from = isIsoDate(query.from) ? query.from : fallback.from
  const to = isIsoDate(query.to) ? query.to : fallback.to
  const publisher = query.publisher === 'google' || query.publisher === 'meta' ? query.publisher : ''
  const length = dayCount(from, to)
  if (length < 1 || length > 366) return fallback
  return { from, to, publisher }
}
