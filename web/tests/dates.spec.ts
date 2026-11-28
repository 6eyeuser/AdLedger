import { describe, expect, it } from 'vitest'
import {
  DEMO_TODAY,
  dayCount,
  eachDay,
  presetForRange,
  previousPeriod,
  rangeForPreset,
  resolveFilters,
} from '../src/lib/dates'

describe('report date ranges', () => {
  it('uses the spec demo today by default', () => {
    expect(DEMO_TODAY).toBe('2026-11-28')
  })

  it('builds inclusive presets ending today', () => {
    expect(rangeForPreset('30')).toEqual({ from: '2026-10-30', to: '2026-11-28' })
    expect(rangeForPreset('7')).toEqual({ from: '2026-11-22', to: '2026-11-28' })
    expect(dayCount(rangeForPreset('90').from, rangeForPreset('90').to)).toBe(90)
  })

  it('computes the equal-length period immediately before the range', () => {
    const previous = previousPeriod('2026-11-01', '2026-11-30')
    expect(previous).toEqual({ from: '2026-10-02', to: '2026-10-31' })
    expect(dayCount(previous.from, previous.to)).toBe(30)
  })

  it('lists every calendar day once', () => {
    expect(eachDay('2026-11-26', '2026-11-28')).toEqual(['2026-11-26', '2026-11-27', '2026-11-28'])
    expect(eachDay('2026-11-26', '2026-11-28')).toHaveLength(dayCount('2026-11-26', '2026-11-28'))
  })

  it('detects which preset a range matches', () => {
    expect(presetForRange('2026-10-30', '2026-11-28')).toBe('30')
    expect(presetForRange('2026-10-01', '2026-11-28')).toBe('custom')
  })

  it('falls back to 30 days for invalid URL filters', () => {
    expect(resolveFilters({ from: 'nope', to: '2026-11-28' })).toEqual({
      from: '2026-10-30',
      to: '2026-11-28',
      publisher: '',
    })
    expect(resolveFilters({ from: '2020-01-01', to: '2026-11-28' }).from).toBe('2026-10-30')
  })

  it('accepts a valid URL range and publisher', () => {
    expect(resolveFilters({ from: '2026-11-01', to: '2026-11-28', publisher: 'meta' })).toEqual({
      from: '2026-11-01',
      to: '2026-11-28',
      publisher: 'meta',
    })
  })
})
