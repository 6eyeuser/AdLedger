import type { Live } from '../api/types'

export type PollStatus = 'live' | 'paused' | 'reconnecting'

export interface PollerOptions {
  fetchLive: (signal?: AbortSignal) => Promise<Live>
  onChange: (live: Live) => void
  onStatus?: (status: PollStatus) => void
  onUpdated?: () => void
  intervalMs?: number
  slowIntervalMs?: number
}

/**
 * Polls the live endpoint every 5 s, slows to 30 s after three consecutive
 * failures and reports "reconnecting" (spec section 7). Data is only refetched
 * when dataVersion changes; the caller decides what to reload.
 */
export function createPoller(options: PollerOptions) {
  const intervalMs = options.intervalMs ?? 5_000
  const slowIntervalMs = options.slowIntervalMs ?? 30_000
  let timer: ReturnType<typeof setTimeout> | null = null
  let running = false
  let paused = false
  let failures = 0
  let lastVersion: number | null = null
  let status: PollStatus = 'live'
  let controller: AbortController | null = null

  function setStatus(next: PollStatus): void {
    if (status === next) return
    status = next
    options.onStatus?.(next)
  }

  function clearTimer(): void {
    if (timer !== null) {
      clearTimeout(timer)
      timer = null
    }
  }

  function schedule(delay: number): void {
    clearTimer()
    if (!running || paused) return
    timer = setTimeout(() => {
      void tick()
    }, delay)
  }

  async function tick(): Promise<void> {
    if (!running || paused) return
    controller = new AbortController()
    try {
      const live = await options.fetchLive(controller.signal)
      failures = 0
      setStatus('live')
      options.onUpdated?.()
      if (lastVersion === null || live.dataVersion !== lastVersion) {
        lastVersion = live.dataVersion
        options.onChange(live)
      }
      schedule(intervalMs)
    } catch {
      if (!running || paused) return
      failures += 1
      if (failures >= 3) setStatus('reconnecting')
      schedule(failures >= 3 ? slowIntervalMs : intervalMs)
    }
  }

  return {
    start(): void {
      if (running) return
      running = true
      paused = false
      setStatus('live')
      schedule(0)
    },
    stop(): void {
      running = false
      paused = false
      clearTimer()
      controller?.abort()
      controller = null
    },
    pause(): void {
      if (!running || paused) return
      paused = true
      clearTimer()
      controller?.abort()
      setStatus('paused')
    },
    resume(): void {
      if (!running || !paused) return
      paused = false
      failures = 0
      setStatus('live')
      schedule(0)
    },
    isPaused(): boolean {
      return paused
    },
    getStatus(): PollStatus {
      return status
    },
  }
}
