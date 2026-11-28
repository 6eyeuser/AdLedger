import { ref } from 'vue'
import { defineStore } from 'pinia'
import { endpoints } from '../api/endpoints'
import type { Anomaly } from '../api/types'
import type { ReportFilters } from '../lib/dates'

export const useAnomaliesStore = defineStore('anomalies', () => {
  const items = ref<Anomaly[]>([])
  const loading = ref(false)
  const error = ref<unknown>(null)
  let controller: AbortController | null = null
  let requestId = 0

  async function load(filters: Pick<ReportFilters, 'from' | 'to'>): Promise<void> {
    controller?.abort()
    controller = new AbortController()
    const id = ++requestId
    loading.value = true
    error.value = null
    try {
      const data = await endpoints.anomalies(filters, controller.signal)
      if (id !== requestId) return
      items.value = data.items
    } catch (e) {
      if (id !== requestId || controller.signal.aborted) return
      error.value = e
    } finally {
      if (id === requestId) loading.value = false
    }
  }

  function reset(): void {
    items.value = []
    error.value = null
  }

  return { items, loading, error, load, reset }
})
