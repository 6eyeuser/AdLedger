import { ref } from 'vue'
import { defineStore } from 'pinia'
import { endpoints } from '../api/endpoints'
import type { Attribution, AttributionModel } from '../api/types'
import type { ReportFilters } from '../lib/dates'

export const useAttributionStore = defineStore('attribution', () => {
  const model = ref<AttributionModel>('last')
  const data = ref<Attribution | null>(null)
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
      const result = await endpoints.attribution(model.value, filters, controller.signal)
      if (id !== requestId) return
      data.value = result
    } catch (e) {
      if (id !== requestId || controller.signal.aborted) return
      error.value = e
    } finally {
      if (id === requestId) loading.value = false
    }
  }

  function setModel(next: AttributionModel): void {
    model.value = next
  }

  function reset(): void {
    data.value = null
    error.value = null
  }

  return { model, data, loading, error, load, setModel, reset }
})
