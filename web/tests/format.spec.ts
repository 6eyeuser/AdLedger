import { describe, expect, it } from 'vitest'
import {
  EMPTY,
  formatCurrency,
  formatDate,
  formatDateTime,
  formatNumber,
  formatPercent,
  formatRatio,
} from '../src/lib/format'

describe('formatting', () => {
  it('formats INR with en-IN grouping', () => {
    expect(formatCurrency(120000)).toBe('₹1,20,000')
    expect(formatCurrency(45000.5, 2)).toBe('₹45,000.50')
  })

  it('shows an em dash for null and missing values', () => {
    expect(formatCurrency(null)).toBe(EMPTY)
    expect(formatNumber(undefined)).toBe(EMPTY)
    expect(formatPercent(null)).toBe(EMPTY)
    expect(formatRatio(null)).toBe(EMPTY)
    expect(formatDate(null)).toBe(EMPTY)
    expect(formatDateTime(null)).toBe(EMPTY)
  })

  it('treats CTR as a 0..1 fraction', () => {
    expect(formatPercent(0.0312)).toBe('3.12%')
    expect(formatPercent(1)).toBe('100.00%')
  })

  it('formats ratios with a multiplication sign', () => {
    expect(formatRatio(3.6)).toBe('3.60×')
  })

  it('renders calendar dates without a time zone shift', () => {
    expect(formatDate('2026-11-28')).toBe('28 Nov 2026')
    expect(formatDate('2026-01-01')).toBe('01 Jan 2026')
  })

  it('formats counts with Indian grouping', () => {
    expect(formatNumber(1234567)).toBe('12,34,567')
  })
})
