import { describe, expect, it } from 'vitest'
import { buildHistogram } from '../src/mocks/aggregate'

describe('spend histogram', () => {
  it('returns nothing for no samples', () => {
    expect(buildHistogram([])).toEqual({ bins: [], sampleSize: 0 })
  })

  it('returns one bin when every value matches', () => {
    const histogram = buildHistogram([1200, 1200, 1200])
    expect(histogram.bins).toHaveLength(1)
    expect(histogram.bins[0]).toMatchObject({ from: 1200, to: 1200, count: 3 })
    expect(histogram.sampleSize).toBe(3)
  })

  it('uses ten bins and counts every sample exactly once', () => {
    const values = [100, 150, 200, 250, 300, 350, 400, 450, 500, 550, 1000]
    const histogram = buildHistogram(values)
    expect(histogram.bins).toHaveLength(10)
    expect(histogram.bins.reduce((sum, bin) => sum + bin.count, 0)).toBe(values.length)
    expect(histogram.sampleSize).toBe(values.length)
  })

  it('includes the maximum in the last bin', () => {
    const histogram = buildHistogram([0, 10, 20, 30, 40, 50, 60, 70, 80, 90, 100])
    const last = histogram.bins.at(-1)
    expect(last?.to).toBe(100)
    expect(last?.count).toBeGreaterThanOrEqual(1)
  })
})
