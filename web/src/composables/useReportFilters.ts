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

export function useReportFilters(options: FilterOptions = {}) {
  const route = useRoute()
  const router = useRouter()
  const initial = resolveFilters(route.query as Record<string, unknown>)
  const filters = reactive<ReportFilters>({ ...initial })

  const initialRange = route.query.range as string | undefined
  const initialPreset: RangePreset =
    initialRange === '7' || initialRange === '30' || initialRange === '90' || initialRange === 'custom'
      ? initialRange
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
  function syncQuery(): void {
    if (syncing) return
    syncing = true
    const query: Record<string, string> = {
      range: preset.value,
      from: filters.from,
      to: filters.to,
    }
    if (showPublisher && filters.publisher) query.publisher = filters.publisher
    void router.replace({ query }).finally(() => {
      syncing = false
    })
  }

  watch(filters, syncQuery, { deep: true })
  watch(preset, syncQuery)

  return { filters, preset, days, showPublisher, applyPreset, setRange, setPublisher }
}
