import raw from '../../../fixtures/dataset.json'

export type MockPublisher = 'google' | 'meta'
export type BatchStatus = 'queued' | 'running' | 'succeeded' | 'failed'

export interface CampaignFixture {
  campaignId: number
  name: string
  publisher: MockPublisher
  sourceId: number
}

export interface AdFixture {
  adId: number
  campaignId: number
  name: string
  device: number
}

export interface DailyFixture {
  campaignId: number
  adId: number
  statDate: string
  device: number
  impressions: number
  clicks: number
  spend: number
  conversions: number
  revenue: number
}

export interface AnomalyFixture {
  campaignId: number
  campaignName: string
  statDate: string
  spend: number
  median: number
  mad: number
  score: number
  direction: 'above' | 'below'
}

export interface ChannelFixture {
  channel: string
  conversions: number
  value: number
  share: number
}

export interface AttributionFixture {
  model: string
  totalConversions: number
  totalValue: number
  unattributed: number
  fallback: boolean
  channels: ChannelFixture[]
}

export interface BatchFixture {
  batchId: string
  sourceId: number
  publisher: MockPublisher
  dateFrom: string
  dateTo: string
  status: BatchStatus
  received: number
  inserted: number
  changed: number
  unchanged: number
  stale: number
  duplicate: number
  rejected: number
  error: string | null
  startedAt: string | null
  finishedAt: string | null
}

export interface SourceFixture {
  sourceId: number
  publisher: MockPublisher
  externalAccountId: string
  lastSyncAt: string | null
  lastSyncStatus: BatchStatus
}

export interface Dataset {
  demoToday: string
  tenant: { tenantId: number; name: string }
  dataVersion: number
  sources: SourceFixture[]
  campaigns: CampaignFixture[]
  ads: AdFixture[]
  daily: DailyFixture[]
  anomalies: AnomalyFixture[]
  attribution: Record<string, AttributionFixture>
  touchHistogram: { label: string; count: number }[]
  batches: BatchFixture[]
}

export const dataset = raw as unknown as Dataset

export const campaignById = new Map(dataset.campaigns.map((c) => [c.campaignId, c]))
export const adById = new Map(dataset.ads.map((a) => [a.adId, a]))

export const DEVICE_LABELS: Record<number, string> = {
  1: 'Desktop',
  2: 'Mobile',
  3: 'Tablet',
}

export const MOCK_PASSWORD = 'AdLedger!2026'

export const MOCK_USERS = [
  { email: 'admin@northwind.test', role: 'Admin', tenantName: dataset.tenant.name },
  { email: 'analyst@northwind.test', role: 'Analyst', tenantName: dataset.tenant.name },
  { email: 'viewer@northwind.test', role: 'Viewer', tenantName: dataset.tenant.name },
] as const

export type MockUser = (typeof MOCK_USERS)[number]
