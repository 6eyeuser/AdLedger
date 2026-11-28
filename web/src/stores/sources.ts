import { computed, ref } from 'vue'
import { defineStore } from 'pinia'
import { endpoints } from '../api/endpoints'
import type { Batch, Source } from '../api/types'

export const useSourcesStore = defineStore('sources', () => {
  const sources = ref<Source[]>([])
  const batches = ref<Batch[]>([])
  const total = ref(0)
  const page = ref(1)
  const pageSize = ref(20)
  const loading = ref(false)
  const batchesLoading = ref(false)
  const syncing = ref<number | null>(null)
  const error = ref<unknown>(null)
  const notice = ref<string | null>(null)

  const activeBatches = computed(
    () => batches.value.filter((b) => b.status === 'queued' || b.status === 'running').length,
  )

  async function loadSources(): Promise<void> {
    loading.value = true
    error.value = null
    try {
      const data = await endpoints.sources()
      sources.value = data.items
    } catch (e) {
      error.value = e
    } finally {
      loading.value = false
    }
  }

  async function loadBatches(): Promise<void> {
    batchesLoading.value = true
    try {
      const data = await endpoints.batches(page.value, pageSize.value)
      batches.value = data.items
      total.value = data.total
    } catch (e) {
      error.value = e
    } finally {
      batchesLoading.value = false
    }
  }

  async function load(): Promise<void> {
    await Promise.all([loadSources(), loadBatches()])
  }

  async function sync(sourceId: number, from: string, to: string): Promise<boolean> {
    syncing.value = sourceId
    notice.value = null
    try {
      const result = await endpoints.sync(sourceId, from, to)
      notice.value = `Batch queued: ${result.batchId.slice(0, 8)}…`
      await loadBatches()
      return true
    } catch (e) {
      error.value = e
      return false
    } finally {
      syncing.value = null
    }
  }

  function setPage(next: number): void {
    page.value = next
  }

  function reset(): void {
    sources.value = []
    batches.value = []
    error.value = null
    notice.value = null
  }

  return {
    sources,
    batches,
    total,
    page,
    pageSize,
    loading,
    batchesLoading,
    syncing,
    error,
    notice,
    activeBatches,
    load,
    loadBatches,
    sync,
    setPage,
    reset,
  }
})
