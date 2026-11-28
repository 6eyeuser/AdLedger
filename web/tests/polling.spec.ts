import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { createPoller, type PollStatus } from '../src/lib/polling'
import type { Live } from '../src/api/types'

const live = (dataVersion: number): Live => ({
  dataVersion,
  activeBatches: 0,
  lastSyncAt: '2026-11-28T06:12:04Z',
})

async function flush(): Promise<void> {
  await vi.advanceTimersByTimeAsync(0)
}

describe('live poller', () => {
  beforeEach(() => {
    vi.useFakeTimers()
  })

  afterEach(() => {
    vi.useRealTimers()
  })

  it('polls every 5 seconds and reports a version change once', async () => {
    const fetchLive = vi.fn().mockResolvedValue(live(4))
    const onChange = vi.fn()
    const poller = createPoller({ fetchLive, onChange })

    poller.start()
    await flush()
    expect(fetchLive).toHaveBeenCalledTimes(1)
    expect(onChange).toHaveBeenCalledTimes(1)
    expect(onChange).toHaveBeenCalledWith(expect.objectContaining({ dataVersion: 4 }))

    await vi.advanceTimersByTimeAsync(5_000)
    expect(fetchLive).toHaveBeenCalledTimes(2)
    expect(onChange).toHaveBeenCalledTimes(1)

    poller.stop()
    await vi.advanceTimersByTimeAsync(20_000)
    expect(fetchLive).toHaveBeenCalledTimes(2)
  })

  it('calls onChange when the data version advances', async () => {
    let version = 10
    const onChange = vi.fn()
    const poller = createPoller({ fetchLive: async () => live(version), onChange })

    poller.start()
    await flush()
    version = 11
    await vi.advanceTimersByTimeAsync(5_000)
    expect(onChange).toHaveBeenCalledTimes(2)
    poller.stop()
  })

  it('slows to 30 seconds and reports reconnecting after three failures', async () => {
    const statuses: PollStatus[] = []
    const fetchLive = vi.fn().mockRejectedValue(new Error('offline'))
    const poller = createPoller({
      fetchLive,
      onChange: vi.fn(),
      onStatus: (status) => statuses.push(status),
    })

    poller.start()
    await flush()
    await vi.advanceTimersByTimeAsync(5_000)
    await vi.advanceTimersByTimeAsync(5_000)
    expect(statuses.at(-1)).toBe('reconnecting')

    const calls = fetchLive.mock.calls.length
    await vi.advanceTimersByTimeAsync(5_000)
    expect(fetchLive.mock.calls.length).toBe(calls)
    await vi.advanceTimersByTimeAsync(25_000)
    expect(fetchLive.mock.calls.length).toBeGreaterThan(calls)
    poller.stop()
  })

  it('pauses and resumes', async () => {
    const fetchLive = vi.fn().mockResolvedValue(live(1))
    const poller = createPoller({ fetchLive, onChange: vi.fn() })

    poller.start()
    await flush()
    poller.pause()
    expect(poller.isPaused()).toBe(true)
    await vi.advanceTimersByTimeAsync(20_000)
    expect(fetchLive).toHaveBeenCalledTimes(1)

    poller.resume()
    expect(poller.isPaused()).toBe(false)
    await flush()
    expect(fetchLive).toHaveBeenCalledTimes(2)
    poller.stop()
  })
})
