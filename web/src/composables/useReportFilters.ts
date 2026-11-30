import { computed, reactive, ref, watch } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import {
  dayCount,
  presetForRange,
  rangeForPreset,
  resolveFilters,
  type RangePreset,
  type ReportFilters,
} from '../lib/dates'

export interface FilterOptions {
  publisher?: boolean
}

const STORAGE_KEY = 'adledger_active_range'

export function useReportFilters(options: FilterOptions = {}) {
  const route = useRoute()
  const router = useRouter()

  // Read saved range from sessionStorage if URL has no explicit query
  let savedRange: { range?: string; from?: string; to?: string } = {}
  try {
    const raw = sessionStorage.getItem(STORAGE_KEY)
    if (raw) savedRange = JSON.parse(raw)
  } catch {
    // ignore storage errors
  }

  const mergedQuery = {
    ...savedRange,
    ...(route.query as Record<string, unknown>),
  }

  const initial = resolveFilters(mergedQuery)
  const filters = reactive<ReportFilters>({ ...initial })

  const rawRange = (route.query.range as string) || savedRange.range
  const initialPreset: RangePreset =
    rawRange === '7' || rawRange === '30' || rawRange === '90' || rawRange === 'custom'
      ? rawRange
      : presetForRange(initial.from, initial.to)

  const preset = ref<RangePreset>(initialPreset)
  const days = computed(() => dayCount(filters.from, filters.to))
  const showPublisher = options.publisher !== false

  function applyPreset(next: RangePreset): void {
    preset.value = next
    if (next === 'custom') return
    const range = rangeForPreset(next)
    filters.from = range.from
    filters.to = range.to
  }

  function setRange(from: string, to: string): void {
    if (!from || !to) return
    filters.from = from
    filters.to = to
    preset.value = presetForRange(from, to)
  }

  function setPublisher(publisher: '' | 'google' | 'meta'): void {
    filters.publisher = publisher
  }

  let syncing = false
  function syncState(): void {
    if (syncing) return
    syncing = true

    const query: Record<string, string> = {
      range: preset.value,
      from: filters.from,
      to: filters.to,
    }
    if (showPublisher && filters.publisher) query.publisher = filters.publisher

    // Persist to session so switching to Campaigns and back preserves 90 days
    try {
      sessionStorage.setItem(STORAGE_KEY, JSON.stringify(query))
    } catch {
      // ignore storage errors
    }

    void router.replace({ query }).finally(() => {
      syncing = false
    })
  }

  watch(filters, syncState, { deep: true })
  watch(preset, syncState)

  return { filters, preset, days, showPublisher, applyPreset, setRange, setPublisher }
}
