import { ref } from 'vue'
import { defineStore } from 'pinia'
import { endpoints, type CampaignQuery } from '../api/endpoints'
import type { CampaignDetail, CampaignList } from '../api/types'
import type { ReportFilters } from '../lib/dates'

export const useCampaignsStore = defineStore('campaigns', () => {
  const list = ref<CampaignList | null>(null)
  const detail = ref<CampaignDetail | null>(null)
  const topBySpend = ref<CampaignList | null>(null)
  const loading = ref(false)
  const detailLoading = ref(false)
  const exporting = ref(false)
  const error = ref<unknown>(null)
  const detailError = ref<unknown>(null)

  let listController: AbortController | null = null
  let detailController: AbortController | null = null
  let listRequestId = 0
  let detailRequestId = 0

  async function load(query: CampaignQuery): Promise<void> {
    listController?.abort()
    listController = new AbortController()
    const id = ++listRequestId
    loading.value = true
    error.value = null
    try {
      const data = await endpoints.campaigns(query, listController.signal)
      if (id !== listRequestId) return
      list.value = data
    } catch (e) {
      if (id !== listRequestId || listController.signal.aborted) return
      error.value = e
    } finally {
      if (id === listRequestId) loading.value = false
    }
  }

  /** Overview's "top 5 campaigns" and the campaigns page's top-10 chart. */
  async function loadTop(filters: ReportFilters, pageSize: number, signal?: AbortSignal): Promise<void> {
    try {
      topBySpend.value = await endpoints.campaigns(
        { ...filters, sort: 'spend', dir: 'desc', page: 1, pageSize },
        signal,
      )
    } catch (e) {
      if (signal?.aborted) return
      topBySpend.value = null
      error.value = e
    }
  }

  async function loadDetail(id: number, filters: ReportFilters): Promise<void> {
    detailController?.abort()
    detailController = new AbortController()
    const request = ++detailRequestId
    detailLoading.value = true
    detailError.value = null
    detail.value = null
    try {
      const data = await endpoints.campaign(id, filters, detailController.signal)
      if (request !== detailRequestId) return
      detail.value = data
    } catch (e) {
      if (request !== detailRequestId || detailController.signal.aborted) return
      detailError.value = e
    } finally {
      if (request === detailRequestId) detailLoading.value = false
    }
  }

  async function exportCsv(query: CampaignQuery): Promise<boolean> {
    exporting.value = true
    try {
      const response = await endpoints.exportCsv(query)
      const blob = await response.blob()
      const url = URL.createObjectURL(blob)
      const link = document.createElement('a')
      link.href = url
      link.download = `adledger-campaigns-${query.from}_${query.to}.csv`
      document.body.appendChild(link)
      link.click()
      link.remove()
      URL.revokeObjectURL(url)
      return true
    } catch (e) {
      error.value = e
      return false
    } finally {
      exporting.value = false
    }
  }

  function reset(): void {
    list.value = null
    detail.value = null
    topBySpend.value = null
    error.value = null
    detailError.value = null
  }

  return {
    list,
    detail,
    topBySpend,
    loading,
    detailLoading,
    exporting,
    error,
    detailError,
    load,
    loadTop,
    loadDetail,
    exportCsv,
    reset,
  }
})
