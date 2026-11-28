// Deterministic fixture generator for the M1 frontend (MSW) and contract tests.
// Same seed always produces the same dataset: DEMO_TODAY=2026-11-28, 90 days, 12 campaigns,
// 4 ads each, 3 devices. Anomalies use the spec's MAD formula so the numbers are derived,
// never invented per screen.
import { mkdirSync, writeFileSync } from 'node:fs'
import { dirname, resolve } from 'node:path'
import { fileURLToPath } from 'node:url'

const HERE = dirname(fileURLToPath(import.meta.url))
export const DEMO_TODAY = '2026-11-28'
const DAYS = 90
const SEED = 20261128

function mulberry32(seed) {
  let a = seed >>> 0
  return () => {
    a = (a + 0x6d2b79f5) >>> 0
    let t = a
    t = Math.imul(t ^ (t >>> 15), t | 1)
    t ^= t + Math.imul(t ^ (t >>> 7), t | 61)
    return ((t ^ (t >>> 14)) >>> 0) / 4294967296
  }
}

export function addDays(iso, days) {
  const d = new Date(`${iso}T00:00:00.000Z`)
  d.setUTCDate(d.getUTCDate() + days)
  return d.toISOString().slice(0, 10)
}

const rand = mulberry32(SEED)
const between = (min, max) => min + rand() * (max - min)
const round2 = (n) => Math.round(n * 100) / 100

const CAMPAIGNS = [
  { name: 'Diwali Search', publisher: 'google', sourceId: 1 },
  { name: 'Festive Brand Lift', publisher: 'google', sourceId: 1 },
  { name: 'Remarketing Q4', publisher: 'google', sourceId: 1 },
  { name: 'YouTube Launch', publisher: 'google', sourceId: 1 },
  { name: 'Shopping Retarget', publisher: 'google', sourceId: 1 },
  { name: 'Search Prospecting', publisher: 'google', sourceId: 1 },
  { name: 'Meta Prospecting', publisher: 'meta', sourceId: 2 },
  { name: 'Instagram Reels', publisher: 'meta', sourceId: 2 },
  { name: 'Story Ads', publisher: 'meta', sourceId: 2 },
  { name: 'Lookalike Testing', publisher: 'meta', sourceId: 2 },
  { name: 'Advantage+ Sales', publisher: 'meta', sourceId: 2 },
  { name: 'Lead Gen Carousel', publisher: 'meta', sourceId: 2 },
]

const AD_VARIANTS = ['Exact', 'Phrase', 'Broad', 'Retarget']
const AD_DEVICES = [1, 2, 3, 1]

const campaigns = CAMPAIGNS.map((c, i) => ({
  campaignId: 101 + i,
  name: c.name,
  publisher: c.publisher,
  sourceId: c.sourceId,
}))

const ads = []
for (const campaign of campaigns) {
  AD_VARIANTS.forEach((variant, i) => {
    ads.push({
      adId: campaign.campaignId * 10 + i + 1,
      campaignId: campaign.campaignId,
      name: `${campaign.name} — ${variant}`,
      device: AD_DEVICES[i],
    })
  })
}

// Injected source restatements: one clear spike, one drop, one smaller spike.
const SPIKES = {
  [`${campaigns[2].campaignId}:2026-11-26`]: 2.8,
  [`${campaigns[7].campaignId}:2026-11-25`]: 0.35,
  [`${campaigns[10].campaignId}:2026-11-27`]: 2.2,
}

const daily = []
const dailyByCampaign = new Map()

for (const [index, campaign] of campaigns.entries()) {
  const scale = 0.55 + ((index * 37) % 91) / 100
  const cpc = campaign.publisher === 'google' ? between(9, 18) : between(5, 11)
  // CPA and order value are chosen so ROAS lands in a believable 1.1x–6x band.
  const cpa = campaign.publisher === 'google' ? between(320, 780) : between(260, 640)
  const aov = between(950, 1900)

  for (let dayOffset = -DAYS + 1; dayOffset <= 0; dayOffset += 1) {
    const statDate = addDays(DEMO_TODAY, dayOffset)
    const spike = SPIKES[`${campaign.campaignId}:${statDate}`] ?? 1
    // gentle weekly rhythm and trend, deterministic from the seed
    const weekday = new Date(`${statDate}T00:00:00.000Z`).getUTCDay()
    const weekly = weekday === 0 || weekday === 6 ? 0.86 : 1
    const trend = 1 + dayOffset / 900

    for (const ad of ads.filter((a) => a.campaignId === campaign.campaignId)) {
      const base = 9000 * scale * weekly * trend * spike * between(0.82, 1.18)
      const impressions = Math.round(base)
      const clicks = Math.max(1, Math.round(impressions * between(0.018, 0.048)))
      const spend = round2(clicks * cpc * between(0.94, 1.08))
      const conversions = Math.max(0, Math.round((spend / cpa) * between(0.85, 1.15)))
      const revenue = round2(conversions * aov * between(0.92, 1.08))
      daily.push({
        campaignId: campaign.campaignId,
        adId: ad.adId,
        statDate,
        device: ad.device,
        impressions,
        clicks,
        spend,
        conversions,
        revenue,
      })
      const key = `${campaign.campaignId}:${statDate}`
      const cur = dailyByCampaign.get(key) ?? 0
      dailyByCampaign.set(key, cur + spend)
    }
  }
}

const median = (values) => {
  if (values.length === 0) return 0
  const sorted = [...values].sort((a, b) => a - b)
  const mid = Math.floor(sorted.length / 2)
  return sorted.length % 2 ? sorted[mid] : (sorted[mid - 1] + sorted[mid]) / 2
}

const anomalies = []
for (const campaign of campaigns) {
  for (let dayOffset = -6; dayOffset <= 0; dayOffset += 1) {
    const statDate = addDays(DEMO_TODAY, dayOffset)
    const spend = round2(dailyByCampaign.get(`${campaign.campaignId}:${statDate}`) ?? 0)
    const baseline = []
    for (let back = 15; back >= 1; back -= 1) {
      const d = addDays(statDate, -back)
      const v = dailyByCampaign.get(`${campaign.campaignId}:${d}`)
      if (v !== undefined) baseline.push(v)
    }
    if (baseline.length < 10) continue
    const med = median(baseline)
    const mad = median(baseline.map((v) => Math.abs(v - med)))
    if (mad === 0) continue
    const score = (0.6745 * (spend - med)) / mad
    const material = Math.abs(spend - med) >= Math.max(500, 0.3 * med)
    if (Math.abs(score) >= 3.5 && material) {
      anomalies.push({
        campaignId: campaign.campaignId,
        campaignName: campaign.name,
        statDate,
        spend,
        median: round2(med),
        mad: round2(mad),
        score: Math.round(score * 1000) / 1000,
        direction: score > 0 ? 'above' : 'below',
      })
    }
  }
}
anomalies.sort((a, b) => b.statDate.localeCompare(a.statDate) || a.campaignName.localeCompare(b.campaignName))

const CHANNELS = ['google_search', 'meta_social', 'youtube', 'display', 'email']
const ATTRIBUTED_TOTAL = 8420
const CHANNEL_VALUES = {
  first: [2980, 2410, 1080, 980, 970],
  last: [2210, 2820, 990, 1180, 1220],
  linear: [2640, 2560, 1010, 1050, 1160],
  'time-decay': [2540, 2700, 1035, 1010, 1135],
  shapley: [2590, 2680, 1005, 1075, 1070],
}
const VALUE_FACTOR = { google_search: 1.16, meta_social: 0.94, youtube: 1.05, display: 0.83, email: 1.12 }
const AVG_ORDER_VALUE = 14200

const attribution = Object.fromEntries(
  Object.entries(CHANNEL_VALUES).map(([model, counts]) => [
    model,
    {
      model,
      totalConversions: ATTRIBUTED_TOTAL,
      totalValue: round2(counts.reduce((sum, c, i) => sum + c * AVG_ORDER_VALUE * VALUE_FACTOR[CHANNELS[i]], 0)),
      unattributed: 312,
      fallback: false,
      channels: counts.map((conversions, i) => ({
        channel: CHANNELS[i],
        conversions,
        value: round2(conversions * AVG_ORDER_VALUE * VALUE_FACTOR[CHANNELS[i]]),
        share: conversions / ATTRIBUTED_TOTAL,
      })),
    },
  ]),
)

const touchHistogram = [
  { label: '1', count: 3120 },
  { label: '2', count: 2210 },
  { label: '3', count: 1480 },
  { label: '4', count: 880 },
  { label: '5', count: 470 },
  { label: '6+', count: 260 },
]

const batches = []
const statuses = ['succeeded', 'succeeded', 'succeeded', 'failed', 'succeeded', 'succeeded', 'running', 'succeeded', 'queued', 'succeeded', 'succeeded', 'failed', 'succeeded', 'succeeded']
statuses.forEach((status, i) => {
  const source = i % 3 === 0 ? { sourceId: 2, publisher: 'meta' } : { sourceId: 1, publisher: 'google' }
  const received = status === 'queued' ? 0 : 2000 + i * 37
  const running = status === 'running'
  const failed = status === 'failed'
  const inserted = failed ? 0 : running ? 0 : 3 + (i % 5)
  const changed = failed ? 0 : running ? 0 : i % 4
  const unchanged = failed ? 0 : running ? 0 : received - inserted - changed - (i % 7)
  batches.push({
    batchId: `8f1c9d${(i + 1).toString().padStart(2, '0')}-4a1e-4c7b-9d3a-${(i + 11).toString(16).padStart(12, '0')}`,
    sourceId: source.sourceId,
    publisher: source.publisher,
    dateFrom: addDays(DEMO_TODAY, i === 0 ? -6 : -7),
    dateTo: DEMO_TODAY,
    status,
    received,
    inserted,
    changed,
    unchanged: Math.max(0, unchanged),
    stale: failed ? 0 : i % 3,
    duplicate: failed || running ? 0 : i % 2,
    rejected: failed ? 0 : i % 2,
    error: failed ? 'Mock publisher returned 503 after 3 retries: upstream unavailable' : null,
    startedAt: status === 'queued' ? null : `2026-11-${(27 - (i % 3)).toString().padStart(2, '0')}T0${4 + (i % 5)}:12:0${i % 9}Z`,
    finishedAt: status === 'queued' || running ? null : `2026-11-${(27 - (i % 3)).toString().padStart(2, '0')}T0${4 + (i % 5)}:12:5${i % 9}Z`,
  })
})

const dataset = {
  demoToday: DEMO_TODAY,
  tenant: { tenantId: 1, name: 'Northwind Media' },
  dataVersion: 128,
  sources: [
    {
      sourceId: 1,
      publisher: 'google',
      externalAccountId: 'g-100',
      lastSyncAt: '2026-11-28T06:12:04Z',
      lastSyncStatus: 'succeeded',
    },
    {
      sourceId: 2,
      publisher: 'meta',
      externalAccountId: 'm-100',
      lastSyncAt: '2026-11-28T06:12:31Z',
      lastSyncStatus: 'succeeded',
    },
  ],
  campaigns,
  ads,
  daily,
  anomalies,
  attribution,
  touchHistogram,
  batches,
}

const outPath = resolve(HERE, 'dataset.json')
mkdirSync(HERE, { recursive: true })
writeFileSync(outPath, `${JSON.stringify(dataset)}\n`)

console.log(
  `fixtures/dataset.json: ${campaigns.length} campaigns, ${ads.length} ads, ${daily.length} fact rows, ` +
    `${anomalies.length} anomalies, ${batches.length} batches`,
)
