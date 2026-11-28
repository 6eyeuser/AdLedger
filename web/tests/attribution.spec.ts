import { describe, expect, it } from 'vitest'
import { attributionFor } from '../src/mocks/aggregate'
import { dataset } from '../src/mocks/dataset'
import type { AttributionModel } from '../src/api/types'

const MODELS: AttributionModel[] = ['first', 'last', 'linear', 'time-decay', 'shapley']

describe('attribution fixtures', () => {
  it.each(MODELS)('%s: channel conversions sum to attributed conversions', (model) => {
    const attribution = attributionFor(model)
    const sum = attribution.channels.reduce((total, channel) => total + channel.conversions, 0)
    expect(Math.abs(sum - attribution.totalConversions)).toBeLessThan(0.000001)
  })

  it.each(MODELS)('%s: shares sum to 100%', (model) => {
    const attribution = attributionFor(model)
    const share = attribution.channels.reduce((total, channel) => total + channel.share, 0)
    expect(Math.abs(share - 1)).toBeLessThan(0.000001)
  })

  it('keeps touch histogram counts consistent with attributed conversions', () => {
    const buckets = dataset.touchHistogram
    const total = buckets.reduce((sum, bucket) => sum + bucket.count, 0)
    expect(total).toBe(dataset.attribution.last?.totalConversions)
    expect(buckets.map((bucket) => bucket.label)).toEqual(['1', '2', '3', '4', '5', '6+'])
  })

  it('reports unattributed conversions separately from channel credit', () => {
    const attribution = attributionFor('last')
    expect(attribution.unattributed).toBeGreaterThan(0)
    expect(attribution.channels.some((channel) => channel.channel === 'email')).toBe(true)
  })
})
