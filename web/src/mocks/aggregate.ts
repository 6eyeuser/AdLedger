import { addDays, dayCount, eachDay, previousPeriod, rangeForPreset } from '../lib/dates'
import { campaignById, dataset, DEVICE_LABELS, type DailyFixture, type MockPublisher } from './dataset'
import type {
  AdRow,
  Anomaly,
  AnomalyMarker,
  Attribution,
  AttributionModel,
  Breakdown,
  BreakdownItem,
  CampaignDetail,
  CampaignRow,
  Histogram,
  Metrics,
  PublisherPoint,
  SeriesPoint,
  Totals,
} from '../api/types'

export interface Filters {
  from: string
  to: string
  publisher?: '' | MockPublisher
}

export function round2(value: number): number {
  return Math.round(value * 100) / 100
}

const ZERO: Metrics = { impressions: 0, clicks: 0, spend: 0, conversions: 0, revenue: 0 }

export function sumMetrics(rows: DailyFixture[]): Metrics {
  return rows.reduce<Metrics>(
    (acc, row) => ({
      impressions: acc.impressions + row.impressions,
      clicks: acc.clicks + row.clicks,
      spend: acc.spend + row.spend,
      conversions: acc.conversions + row.conversions,
      revenue: acc.revenue + row.revenue,
    }),
    { ...ZERO },
  )
}

/** Ratios come from summed values; a zero denominator gives null. */
export function toTotals(metrics: Metrics): Totals {
  return {
    impressions: metrics.impressions,
    clicks: metrics.clicks,
    spend: round2(metrics.spend),
    conversions: metrics.conversions,
    revenue: round2(metrics.revenue),
    ctr: metrics.impressions === 0 ? null : metrics.clicks / metrics.impressions,
    cpc: metrics.clicks === 0 ? null : round2(metrics.spend / metrics.clicks),
    cpa: metrics.conversions === 0 ? null : round2(metrics.spend / metrics.conversions),
    roas: metrics.spend === 0 ? null : round2(metrics.revenue / metrics.spend),
  }
}

export const emptyTotals = (): Totals => ({
  ...ZERO,
  spend: 0,
  revenue: 0,
  ctr: null,
  cpc: null,
  cpa: null,
  roas: null,
})

export function matchesPublisher(campaignId: number, publisher?: string): boolean {
  if (!publisher) return true
  return campaignById.get(campaignId)?.publisher === publisher
}

export function rowsFor(filters: Filters): DailyFixture[] {
  return dataset.daily.filter(
    (row) =>
      row.statDate >= filters.from &&
      row.statDate <= filters.to &&
      matchesPublisher(row.campaignId, filters.publisher),
  )
}

export function totalsFor(filters: Filters): Totals {
  return toTotals(sumMetrics(rowsFor(filters)))
}

export function previousTotalsFor(filters: Filters): Totals | null {
  const previous = previousPeriod(filters.from, filters.to)
  if (previous.from < addDays(dataset.demoToday, -89)) return null
  return totalsFor({ ...filters, from: previous.from, to: previous.to })
}

export function seriesFor(filters: Filters, metrics: (keyof Metrics)[] = ['spend', 'revenue', 'clicks', 'conversions']): SeriesPoint[] {
  const rows = rowsFor(filters)
  const byDate = new Map<string, Metrics>()
  for (const day of eachDay(filters.from, filters.to)) byDate.set(day, { ...ZERO })
  for (const row of rows) {
    const bucket = byDate.get(row.statDate)
    if (!bucket) continue
    bucket.impressions += row.impressions
    bucket.clicks += row.clicks
    bucket.spend += row.spend
    bucket.conversions += row.conversions
    bucket.revenue += row.revenue
  }
  return [...byDate.entries()].map(([date, m]) => {
    const point = { date } as SeriesPoint
    for (const key of metrics) point[key] = key === 'spend' || key === 'revenue' ? round2(m[key]) : m[key]
    return point
  })
}

export function byPublisher(filters: Filters): PublisherPoint[] {
  const rows = rowsFor(filters)
  const publishers: MockPublisher[] = filters.publisher ? [filters.publisher] : ['google', 'meta']
  return publishers.map((publisher) => {
    const subset = rows.filter((row) => campaignById.get(row.campaignId)?.publisher === publisher)
    const metrics = sumMetrics(subset)
    return { publisher, ...metrics, spend: round2(metrics.spend), revenue: round2(metrics.revenue) } as PublisherPoint
  })
}

export function campaignRows(filters: Filters, search = ''): CampaignRow[] {
  const rows = rowsFor(filters)
  const needle = search.trim().toLowerCase()
  return dataset.campaigns
    .filter((campaign) => matchesPublisher(campaign.campaignId, filters.publisher))
    .filter((campaign) => (needle ? campaign.name.toLowerCase().includes(needle) : true))
    .map((campaign) => {
      const metrics = sumMetrics(rows.filter((row) => row.campaignId === campaign.campaignId))
      return {
        campaignId: campaign.campaignId,
        name: campaign.name,
        publisher: campaign.publisher,
        ...toTotals(metrics),
      }
    })
}

export type CampaignSortKey =
  | 'name'
  | 'impressions'
  | 'clicks'
  | 'ctr'
  | 'spend'
  | 'conversions'
  | 'cpa'
  | 'roas'

export const CAMPAIGN_SORTS: CampaignSortKey[] = [
  'name',
  'impressions',
  'clicks',
  'ctr',
  'spend',
  'conversions',
  'cpa',
  'roas',
]

export function sortCampaigns(rows: CampaignRow[], sort: CampaignSortKey, dir: 'asc' | 'desc'): CampaignRow[] {
  const factor = dir === 'asc' ? 1 : -1
  return [...rows].sort((a, b) => {
    if (sort === 'name') return a.name.localeCompare(b.name) * factor
    const left = a[sort]
    const right = b[sort]
    if (left === null && right === null) return 0
    if (left === null) return 1
    if (right === null) return -1
    return (Number(left) - Number(right)) * factor
  })
}

export function breakdownByDevice(filters: Filters): Breakdown {
  const rows = rowsFor(filters)
  const totalSpend = rows.reduce((sum, row) => sum + row.spend, 0)
  const items: BreakdownItem[] = [1, 2, 3].map((device) => {
    const spend = rows.filter((row) => row.device === device).reduce((sum, row) => sum + row.spend, 0)
    return {
      label: DEVICE_LABELS[device],
      spend: round2(spend),
      share: totalSpend === 0 ? 0 : spend / totalSpend,
    }
  })
  return { items: items.filter((item) => item.spend > 0) }
}

/** Daily campaign spend values (devices summed per campaign-day). */
export function campaignDaySpend(filters: Filters): number[] {
  const rows = rowsFor(filters)
  if (rows.length === 0) return []
  const byCampaignDay = new Map<string, number>()
  for (const row of rows) {
    const key = `${row.campaignId}:${row.statDate}`
    byCampaignDay.set(key, (byCampaignDay.get(key) ?? 0) + row.spend)
  }
  return [...byCampaignDay.values()].map(round2)
}

/** Ten equal-width bins; the last includes the maximum; equal values give one bin. */
export function buildHistogram(values: number[]): Histogram {
  if (values.length === 0) return { bins: [], sampleSize: 0 }
  const min = Math.min(...values)
  const max = Math.max(...values)
  if (min === max) return { bins: [{ from: round2(min), to: round2(max), count: values.length }], sampleSize: values.length }

  const width = (max - min) / 10
  const bins = Array.from({ length: 10 }, (_, index) => ({
    from: round2(min + index * width),
    to: index === 9 ? round2(max) : round2(min + (index + 1) * width),
    count: 0,
  }))

  for (const value of values) {
    let index = Math.floor((value - min) / width)
    if (index >= 10) index = 9
    if (index < 0) index = 0
    const bin = bins[index]
    if (bin) bin.count += 1
  }

  return { bins, sampleSize: values.length }
}

export function histogramFor(filters: Filters): Histogram {
  return buildHistogram(campaignDaySpend(filters))
}

export function campaignDetail(id: number, filters: Omit<Filters, 'publisher'>): CampaignDetail | null {
  const campaign = campaignById.get(id)
  if (!campaign) return null
  const scoped: Filters = { from: filters.from, to: filters.to }
  const metrics = sumMetrics(rowsFor(scoped).filter((row) => row.campaignId === id))

  const markers: AnomalyMarker[] = dataset.anomalies
    .filter((a) => a.campaignId === id && a.statDate >= filters.from && a.statDate <= filters.to)
    .map((a) => ({ date: a.statDate, score: a.score, direction: a.direction }))

  const ads: AdRow[] = dataset.ads
    .filter((ad) => ad.campaignId === id)
    .map((ad) => {
      const adMetrics = sumMetrics(rowsFor(scoped).filter((row) => row.adId === ad.adId))
      return { adId: ad.adId, name: ad.name, ...toTotals(adMetrics) }
    })

  return {
    campaign: { campaignId: campaign.campaignId, name: campaign.name, publisher: campaign.publisher },
    totals: toTotals(metrics),
    previous: previousTotalsFor(scoped),
    series: seriesFor(scoped).filter((point) => {
      return dataset.daily.some((row) => row.campaignId === id && row.statDate === point.date)
    }),
    anomalies: markers,
    ads,
  }
}

export function campaignSeries(id: number, filters: Omit<Filters, 'publisher'>): SeriesPoint[] {
  const rows = dataset.daily.filter(
    (row) => row.campaignId === id && row.statDate >= filters.from && row.statDate <= filters.to,
  )
  const byDate = new Map<string, Metrics>()
  for (const row of rows) {
    const bucket = byDate.get(row.statDate) ?? { ...ZERO }
    bucket.impressions += row.impressions
    bucket.clicks += row.clicks
    bucket.spend += row.spend
    bucket.conversions += row.conversions
    bucket.revenue += row.revenue
    byDate.set(row.statDate, bucket)
  }
  return [...byDate.entries()]
    .sort(([a], [b]) => a.localeCompare(b))
    .map(([date, m]) => ({
      date,
      impressions: m.impressions,
      clicks: m.clicks,
      spend: round2(m.spend),
      conversions: m.conversions,
      revenue: round2(m.revenue),
    }))
}

export function anomaliesFor(filters: Omit<Filters, 'publisher'>): Anomaly[] {
  return dataset.anomalies.filter((a) => a.statDate >= filters.from && a.statDate <= filters.to)
}

export function attributionFor(model: AttributionModel): Attribution {
  const fixture = dataset.attribution[model] ?? dataset.attribution.last
  return {
    model,
    totalConversions: fixture.totalConversions,
    totalValue: fixture.totalValue,
    unattributed: fixture.unattributed,
    fallback: fixture.fallback,
    channels: fixture.channels.map((channel) => ({
      channel: channel.channel as Attribution['channels'][number]['channel'],
      conversions: channel.conversions,
      value: channel.value,
      share: channel.share,
    })),
    touchHistogram: dataset.touchHistogram,
  }
}

export function defaultRange(): { from: string; to: string } {
  return rangeForPreset('30', dataset.demoToday)
}

export function clampRange(from: string, to: string): { from: string; to: string } {
  const fallback = defaultRange()
  if (!from || !to) return fallback
  const length = dayCount(from, to)
  if (length < 1 || length > 366) return fallback
  return { from, to }
}
