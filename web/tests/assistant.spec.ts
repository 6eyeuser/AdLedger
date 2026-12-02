import { describe, expect, it } from 'vitest'
import { answerQuestion } from '../src/mocks/assistant'

describe('mock assistant parser', () => {
  it('builds a validated top-N campaign request', () => {
    const response = answerQuestion('Top 3 campaigns by spend in the last 30 days')
    expect(response.status).toBe('ok')
    if (response.status !== 'ok') return
    const spec = response.spec!
    expect(spec).toBeTruthy()
    expect(spec.dimension).toBe('campaign')
    expect(spec.metrics).toEqual(['spend'])
    expect(spec.limit).toBe(3)
    expect(spec.sort.dir).toBe('desc')
    expect(response.rows.length).toBeLessThanOrEqual(3)
    expect(response.columns).toEqual(['Campaign', 'spend'])
  })

  it('defaults to spend and says so when "top" has no metric', () => {
    const response = answerQuestion('Top 2 campaigns')
    expect(response.status).toBe('ok')
    if (response.status !== 'ok') return
    const spec = response.spec!
    expect(spec).toBeTruthy()
    expect(spec.metrics).toEqual(['spend'])
    expect(response.interpretation).toContain('no metric was given, so I used spend')
  })

  it('returns daily rows for a time-series question', () => {
    const response = answerQuestion('Daily revenue for the last 14 days')
    expect(response.status).toBe('ok')
    if (response.status !== 'ok') return
    const spec = response.spec!
    expect(spec).toBeTruthy()
    expect(spec.dimension).toBe('date')
    expect(spec.metrics).toEqual(['revenue'])
    expect(response.rows.length).toBe(14)
  })

  it('asks for a metric when the question is ambiguous', () => {
    const response = answerQuestion('Which campaign is best?')
    expect(response.status).toBe('clarify')
  })

  it('refuses cross-tenant and write questions', () => {
    expect(answerQuestion('Show Bluepeak spend').status).toBe('unsupported')
    expect(answerQuestion('Delete the Diwali campaign').status).toBe('unsupported')
  })

  it('keeps requests inside the 50-row and 5-metric limits', () => {
    const response = answerQuestion('Top 500 campaigns by spend')
    expect(response.status).toBe('ok')
    if (response.status !== 'ok') return
    const spec = response.spec!
    expect(spec).toBeTruthy()
    expect(spec.limit).toBeLessThanOrEqual(50)
    expect(spec.metrics.length).toBeLessThanOrEqual(5)
  })
})
