import { describe, expect, it } from 'vitest'
import { changeBetween, changeText, goodnessFor } from '../src/lib/metrics'

describe('change between periods', () => {
  it('computes percent change and direction', () => {
    expect(changeBetween(100, 120)).toEqual({ pct: 20, direction: 'up' })
    expect(changeBetween(100, 80)?.direction).toBe('down')
  })

  it('returns null when there is nothing to compare', () => {
    expect(changeBetween(null, 10)).toBeNull()
    expect(changeBetween(undefined, 10)).toBeNull()
    expect(changeBetween(0, 10)).toBeNull()
    expect(changeBetween(10, null)).toBeNull()
  })

  it('treats a tiny move as flat', () => {
    expect(changeBetween(100, 100)?.direction).toBe('flat')
  })
})

describe('cost metrics', () => {
  it('rewards a fall in CPC and CPA', () => {
    expect(goodnessFor('cpa', 'down')).toBe('good')
    expect(goodnessFor('cpc', 'down')).toBe('good')
    expect(goodnessFor('cpa', 'up')).toBe('bad')
  })

  it('treats spend changes as neutral', () => {
    expect(goodnessFor('spend', 'up')).toBe('neutral')
    expect(goodnessFor('spend', 'down')).toBe('neutral')
  })

  it('rewards growth in revenue, ROAS and conversions', () => {
    expect(goodnessFor('revenue', 'up')).toBe('good')
    expect(goodnessFor('roas', 'up')).toBe('good')
    expect(goodnessFor('conversions', 'up')).toBe('good')
    expect(goodnessFor('roas', 'down')).toBe('bad')
  })

  it('writes direction as an arrow and a word, not colour alone', () => {
    expect(changeText({ pct: 12.34, direction: 'up' })).toBe('↑ up 12.3%')
    expect(changeText({ pct: -3, direction: 'down' })).toBe('↓ down 3.0%')
    expect(changeText({ pct: 0, direction: 'flat' })).toBe('No change')
  })
})
