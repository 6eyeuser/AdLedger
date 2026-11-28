import { ref } from 'vue'
import { defineStore } from 'pinia'
import { endpoints } from '../api/endpoints'
import type { Breakdown, DashboardSummary, Histogram, Live } from '../api/types'
import type { ReportFilters } from '../lib/dates'

export const useDashboardStore = defineStore('dashboard', () => {
  const summary = ref<DashboardSummary | null>(null)
  const breakdown = ref<Breakdown | null>(null)
  const histogram = ref<Histogram | null>(null)
  const live = ref<Live | null>(null)
  const loading = ref(false)
  const error = ref<unknown>(null)

  let controller: AbortController | null = null
  let requestId = 0

  /** `silent` keeps the current charts on screen while a live update lands. */
  async function load(filters: ReportFilters, options: { silent?: boolean } = {}): Promise<void> {
    controller?.abort()
    controller = new AbortController()
    const id = ++requestId
    const signal = controller.signal
    if (!options.silent) {
      loading.value = true
      error.value = null
    }

    try {
      const [summaryData, breakdownData, histogramData] = await Promise.all([
        endpoints.summary(filters, signal),
        endpoints.breakdown(filters, 'device', signal),
        endpoints.histogram(filters, signal),
      ])
      if (id !== requestId) return
      summary.value = summaryData
      breakdown.value = breakdownData
      histogram.value = histogramData
      error.value = null
    } catch (e) {
      if (id !== requestId || signal.aborted) return
      if (!options.silent) error.value = e
    } finally {
      if (id === requestId) loading.value = false
    }
  }

  /** Live state is fetched by the poller, not cached and never part of a page load. */
  async function fetchLive(signal?: AbortSignal): Promise<Live> {
    live.value = await endpoints.live(signal)
    return live.value
  }

  function reset(): void {
    summary.value = null
    breakdown.value = null
    histogram.value = null
    live.value = null
    error.value = null
  }

  return { summary, breakdown, histogram, live, loading, error, load, fetchLive, reset }
})
