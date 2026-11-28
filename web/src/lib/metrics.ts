export type Direction = 'up' | 'down' | 'flat'
export type Goodness = 'good' | 'bad' | 'neutral'
export type MetricKey = 'spend' | 'revenue' | 'roas' | 'conversions' | 'clicks' | 'impressions' | 'ctr' | 'cpc' | 'cpa'

export interface Change {
  pct: number
  direction: Direction
}

export function changeBetween(previous: number | null | undefined, current: number | null | undefined): Change | null {
  if (previous === null || previous === undefined || current === null || current === undefined) return null
  if (previous === 0) return null
  const pct = ((current - previous) / Math.abs(previous)) * 100
  if (Math.abs(pct) < 0.05) return { pct: 0, direction: 'flat' }
  return { pct, direction: pct > 0 ? 'up' : 'down' }
}

/**
 * Cost metrics improve when they fall. Spend is reported neutrally because a
 * change in spend is neither good nor bad on its own (spec section 7).
 */
export function goodnessFor(metric: MetricKey, direction: Direction): Goodness {
  if (metric === 'spend' || direction === 'flat') return 'neutral'
  const lowerIsBetter = metric === 'cpc' || metric === 'cpa'
  if (lowerIsBetter) return direction === 'down' ? 'good' : 'bad'
  return direction === 'up' ? 'good' : 'bad'
}

/** Text and arrow carry the meaning; colour is only reinforcement. */
export function changeText(change: Change): string {
  if (change.direction === 'flat') return 'No change'
  const arrow = change.direction === 'up' ? '↑' : '↓'
  const word = change.direction === 'up' ? 'up' : 'down'
  return `${arrow} ${word} ${formatChangePct(change.pct)}`
}

export function changeAriaLabel(metric: MetricKey, change: Change): string {
  if (change.direction === 'flat') return `${metric} unchanged versus previous period`
  const word = change.direction === 'up' ? 'up' : 'down'
  const goodness = goodnessFor(metric, change.direction)
  return `${metric} ${word} ${formatChangePct(change.pct)} versus previous period, ${goodness}`
}

function formatChangePct(pct: number): string {
  const abs = Math.abs(pct)
  const value = abs >= 1000 ? Math.round(abs).toLocaleString('en-IN') : abs.toFixed(1)
  return `${value}%`
}
