import { ref } from 'vue'
import { defineStore } from 'pinia'
import { createPoller, type PollStatus } from '../lib/polling'
import { endpoints } from '../api/endpoints'
import type { Live } from '../api/types'

/**
 * One live poller for the shell. Pages watch `dataVersion` and refetch only
 * when it moves, so charts update without a loading flash.
 */
export const useLiveStore = defineStore('live', () => {
  const dataVersion = ref<number | null>(null)
  const activeBatches = ref(0)
  const lastUpdated = ref<Date | null>(null)
  const status = ref<PollStatus>('live')
  const started = ref(false)

  const poller = createPoller({
    fetchLive: (signal) => endpoints.live(signal),
    onChange: (live: Live) => {
      dataVersion.value = live.dataVersion
      activeBatches.value = live.activeBatches
    },
    onStatus: (next) => {
      status.value = next
    },
    onUpdated: () => {
      lastUpdated.value = new Date()
    },
  })

  function start(): void {
    if (started.value) return
    started.value = true
    poller.start()
  }

  function stop(): void {
    started.value = false
    poller.stop()
  }

  function toggle(): void {
    if (poller.isPaused()) poller.resume()
    else poller.pause()
  }

  function isPaused(): boolean {
    return poller.isPaused()
  }

  function pause(): void {
    poller.pause()
  }

  function resume(): void {
    poller.resume()
  }

  return { dataVersion, activeBatches, lastUpdated, status, start, stop, toggle, pause, resume, isPaused }
})
