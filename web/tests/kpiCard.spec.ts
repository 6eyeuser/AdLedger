import { describe, expect, it } from 'vitest'
import { mount } from '@vue/test-utils'
import KpiCard from '../src/components/KpiCard.vue'
import type { Change } from '../src/lib/metrics'

const down: Change = { pct: -8.2, direction: 'down' }
const up: Change = { pct: 12, direction: 'up' }

describe('KpiCard', () => {
  it('marks a falling cost metric as good and says so in text', () => {
    const wrapper = mount(KpiCard, {
      props: { caption: 'CPA', value: '₹250', metric: 'cpa', change: down },
    })
    expect(wrapper.text()).toContain('↓ down 8.2%')
    expect(wrapper.find('.kpi__change--good').exists()).toBe(true)
  })

  it('keeps spend neutral even when it rises', () => {
    const wrapper = mount(KpiCard, {
      props: { caption: 'Spend', value: '₹45,000', metric: 'spend', change: up },
    })
    expect(wrapper.text()).toContain('↑ up 12.0%')
    expect(wrapper.find('.kpi__change--neutral').exists()).toBe(true)
  })

  it('says "No comparison" without a previous period', () => {
    const wrapper = mount(KpiCard, {
      props: { caption: 'Revenue', value: '₹1,20,000', metric: 'revenue', change: null },
    })
    expect(wrapper.text()).toContain('No comparison')
  })

  it('draws a sparkline only when there are enough points', () => {
    const withSpark = mount(KpiCard, {
      props: { caption: 'Spend', value: '₹1', metric: 'spend', sparkline: [1, 2, 3] },
    })
    expect(withSpark.find('polyline').exists()).toBe(true)

    const withoutSpark = mount(KpiCard, {
      props: { caption: 'Spend', value: '₹1', metric: 'spend', sparkline: [1] },
    })
    expect(withoutSpark.find('polyline').exists()).toBe(false)
  })
})
