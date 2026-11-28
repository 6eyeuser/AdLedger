import { describe, expect, it } from 'vitest'
import { sparklinePoints } from '../src/lib/sparkline'

describe('sparklinePoints', () => {
  it('returns an empty string when there are fewer than two points', () => {
    expect(sparklinePoints([])).toBe('')
    expect(sparklinePoints([5])).toBe('')
  })

  it('ignores nulls and keeps one coordinate per number', () => {
    const points = sparklinePoints([1, null, 3, 2])
    expect(points.split(' ')).toHaveLength(3)
  })

  it('flattens a series with a single value to the middle', () => {
    expect(sparklinePoints([4, 4, 4])).toBe('2.00,14.00 48.00,14.00 94.00,14.00')
  })
})
