import { http, HttpResponse, delay } from 'msw'
import { MOCK_PASSWORD, MOCK_USERS, dataset, type MockUser } from './dataset'
import {
  anomaliesFor,
  attributionFor,
  breakdownByDevice,
  campaignDetail,
  campaignRows,
  CAMPAIGN_SORTS,
  histogramFor,
  previousTotalsFor,
  rowsFor,
  seriesFor,
  sortCampaigns,
  totalsFor,
  emptyTotals,
  type CampaignSortKey,
  type Filters,
} from './aggregate'
import { answerQuestion } from './assistant'
import { addDays, dayCount } from '../lib/dates'
import type { AttributionModel, Batch } from '../api/types'

const SESSION_KEY = 'adledger.mock.email'
const ATTRIBUTION_MODELS: AttributionModel[] = ['first', 'last', 'linear', 'time-decay', 'shapley']

let dataVersion = dataset.dataVersion
const batches: Batch[] = dataset.batches.map((batch) => ({ ...batch }))
const sources = dataset.sources.map((source) => ({ ...source }))

type MockScenario = 'none' | 'empty' | 'error' | 'slow'

/** ?mock=empty|error|slow is a development-only switch (spec section 7). */
function currentScenario(): MockScenario {
  if (typeof window === 'undefined') return 'none'
  const value = new URL(window.location.href).searchParams.get('mock')
  return value === 'empty' || value === 'error' || value === 'slow' ? value : 'none'
}

function problem(status: number, title: string, detail: string): Response {
  return HttpResponse.json(
    {
      type: `https://adledger.local/errors/${status}`,
      title,
      status,
      detail,
      traceId: `mock-${status}-${Math.abs(hash(detail)).toString(16).slice(0, 12)}`,
    },
    { status, headers: { 'Content-Type': 'application/problem+json' } },
  )
}

function hash(value: string): number {
  let h = 0
  for (let i = 0; i < value.length; i += 1) h = (Math.imul(31, h) + value.charCodeAt(i)) | 0
  return h
}

function guarded<T extends Record<string, unknown>>(build: () => T, empty: () => T) {
  return async (): Promise<Response> => {
    const scenario = currentScenario()
    if (scenario === 'slow') await delay(1500)
    if (scenario === 'error') return problem(500, 'Simulated failure', 'The mock scenario ?mock=error is active.')
    return HttpResponse.json(scenario === 'empty' ? empty() : build())
  }
}

function session(): MockUser | null {
  if (typeof window === 'undefined') return null
  const email = window.localStorage.getItem(SESSION_KEY)
  return MOCK_USERS.find((user) => user.email === email) ?? null
}

function filtersFrom(url: URL): Filters & { signal?: AbortSignal } {
  const to = url.searchParams.get('to') ?? dataset.demoToday
  const from = url.searchParams.get('from') ?? addDays(to, -29)
  const publisherParam = url.searchParams.get('publisher')
  const publisher = publisherParam === 'google' || publisherParam === 'meta' ? publisherParam : ''
  const length = dayCount(from, to)
  if (length < 1 || length > 366) {
    return { from: addDays(to, -29), to, publisher }
  }
  return { from, to, publisher }
}

function emptySummary(filters: Filters) {
  return {
    totals: emptyTotals(),
    previous: null,
    series: [],
    byPublisher: [],
    freshness: [],
    anomalyCount: 0,
    range: { from: filters.from, to: filters.to },
  }
}

function batchStep(): void {
  const queued = batches.find((batch) => batch.status === 'queued')
  if (queued) {
    queued.status = 'running'
    queued.startedAt = new Date().toISOString()
    return
  }
  const running = batches.find((batch) => batch.status === 'running')
  if (running) {
    running.status = 'succeeded'
    running.finishedAt = new Date().toISOString()
    running.inserted = 2
    running.changed = 1
    running.unchanged = Math.max(0, running.received - 3)
    const source = sources.find((s) => s.sourceId === running.sourceId)
    if (source) {
      source.lastSyncAt = running.finishedAt
      source.lastSyncStatus = 'succeeded'
    }
    dataVersion += 1
  }
}

/** CSV cells starting with =, +, - or @ get an apostrophe prefix (spec section 5). */
function csvCell(value: string | number | null): string {
  const text = value === null ? '' : String(value)
  const safe = /^[=+\-@]/.test(text) ? `'${text}` : text
  return /[",\n]/.test(safe) ? `"${safe.replace(/"/g, '""')}"` : safe
}

export const handlers = [
  http.post('/api/v1/auth/login', async ({ request }) => {
    const body = (await request.json()) as { email?: string; password?: string }
    const email = (body.email ?? '').trim().toLowerCase()
    const user = MOCK_USERS.find((candidate) => candidate.email === email)
    if (!user || body.password !== MOCK_PASSWORD) {
      return problem(401, 'Unauthorized', 'Email or password is incorrect.')
    }
    window.localStorage.setItem(SESSION_KEY, user.email)
    return HttpResponse.json(user)
  }),

  http.post('/api/v1/auth/logout', () => {
    window.localStorage.removeItem(SESSION_KEY)
    return new HttpResponse(null, { status: 204 })
  }),

  http.get('/api/v1/auth/me', () => {
    const user = session()
    if (!user) return problem(401, 'Unauthorized', 'Not signed in.')
    return HttpResponse.json(user, { headers: { 'Cache-Control': 'no-store' } })
  }),

  http.get('/api/v1/dashboard/summary', ({ request }) => {
    const filters = filtersFrom(new URL(request.url))
    return guarded(
      () => ({
        totals: totalsFor(filters),
        previous: previousTotalsFor(filters),
        series: seriesFor(filters),
        byPublisher: [
          ...(filters.publisher === 'meta' ? [] : [publisherPoint('google', filters)]),
          ...(filters.publisher === 'google' ? [] : [publisherPoint('meta', filters)]),
        ],
        freshness: sources.map((source) => ({
          publisher: source.publisher,
          lastSyncAt: source.lastSyncAt,
          status: source.lastSyncStatus,
        })),
        anomalyCount: anomaliesFor(filters).length,
      }),
      () => emptySummary(filters),
    )()
  }),

  http.get('/api/v1/dashboard/breakdown', ({ request }) => {
    const filters = filtersFrom(new URL(request.url))
    return guarded(
      () => breakdownByDevice(filters),
      () => ({ items: [] }),
    )()
  }),

  http.get('/api/v1/dashboard/histogram', ({ request }) => {
    const filters = filtersFrom(new URL(request.url))
    return guarded(
      () => histogramFor(filters),
      () => ({ bins: [], sampleSize: 0 }),
    )()
  }),

  http.get('/api/v1/dashboard/live', () => {
    const lastSyncAt = sources
      .map((source) => source.lastSyncAt)
      .filter((value): value is string => Boolean(value))
      .sort()
      .at(-1)
    return HttpResponse.json(
      {
        dataVersion,
        activeBatches: batches.filter((b) => b.status === 'queued' || b.status === 'running').length,
        lastSyncAt: lastSyncAt ?? null,
      },
      { headers: { 'Cache-Control': 'no-store' } },
    )
  }),

  http.get('/api/v1/campaigns/export.csv', ({ request }) => {
    const user = session()
    if (!user) return problem(401, 'Unauthorized', 'Not signed in.')
    if (user.role === 'Viewer') return problem(403, 'Forbidden', 'Your role cannot export reports.')
    const filters = filtersFrom(new URL(request.url))
    const url = new URL(request.url)
    const search = url.searchParams.get('search') ?? ''
    const sortParam = url.searchParams.get('sort') ?? 'spend'
    const sort = (CAMPAIGN_SORTS as string[]).includes(sortParam) ? (sortParam as CampaignSortKey) : 'spend'
    const dir = url.searchParams.get('dir') === 'asc' ? 'asc' : 'desc'
    const rows = sortCampaigns(campaignRows(filters, search), sort, dir)
    const header = [
      'campaignId',
      'name',
      'publisher',
      'impressions',
      'clicks',
      'spend',
      'conversions',
      'revenue',
      'ctr',
      'cpc',
      'cpa',
      'roas',
    ]
    const body = rows.map((row) =>
      [
        row.campaignId,
        row.name,
        row.publisher,
        row.impressions,
        row.clicks,
        row.spend,
        row.conversions,
        row.revenue,
        row.ctr,
        row.cpc,
        row.cpa,
        row.roas,
      ]
        .map(csvCell)
        .join(','),
    )
    const csv = [header.join(','), ...body].join('\r\n')
    return new HttpResponse(csv, {
      status: 200,
      headers: {
        'Content-Type': 'text/csv; charset=utf-8',
        'Content-Disposition': `attachment; filename="adledger-campaigns-${filters.from}_${filters.to}.csv"`,
      },
    })
  }),

  http.get('/api/v1/campaigns', ({ request }) => {
    const url = new URL(request.url)
    const filters = filtersFrom(url)
    const search = url.searchParams.get('search') ?? ''
    const sortParam = url.searchParams.get('sort') ?? 'spend'
    const page = Math.max(1, Number(url.searchParams.get('page') ?? 1))
    const pageSize = Math.min(100, Math.max(1, Number(url.searchParams.get('pageSize') ?? 20)))
    if (!(CAMPAIGN_SORTS as string[]).includes(sortParam)) {
      return problem(400, 'Invalid sort', `sort must be one of ${CAMPAIGN_SORTS.join(', ')}`)
    }
    const dir = url.searchParams.get('dir') === 'asc' ? 'asc' : 'desc'
    return guarded(
      () => {
        const rows = sortCampaigns(campaignRows(filters, search), sortParam as CampaignSortKey, dir)
        const start = (page - 1) * pageSize
        return { items: rows.slice(start, start + pageSize), page, pageSize, total: rows.length }
      },
      () => ({ items: [], page, pageSize, total: 0 }),
    )()
  }),

  http.get('/api/v1/campaigns/:id', ({ request, params }) => {
    const filters = filtersFrom(new URL(request.url))
    const id = Number(params.id)
    if (!Number.isInteger(id)) return problem(404, 'Not found', 'Campaign is not visible.')
    const detail = campaignDetail(id, { from: filters.from, to: filters.to })
    if (!detail) return problem(404, 'Not found', 'Campaign is not visible.')
    return HttpResponse.json(detail)
  }),

  http.get('/api/v1/sources', () =>
    guarded(
      () => ({ items: sources }),
      () => ({ items: [] }),
    )(),
  ),

  http.post('/api/v1/sources/:id/sync', async ({ request, params }) => {
    const user = session()
    if (!user) return problem(401, 'Unauthorized', 'Not signed in.')
    if (user.role !== 'Admin') return problem(403, 'Forbidden', 'Only an Admin can start a sync.')
    const sourceId = Number(params.id)
    if (!sources.some((source) => source.sourceId === sourceId)) {
      return problem(404, 'Not found', 'Source is not visible.')
    }
    const body = (await request.json()) as { from?: string; to?: string }
    const to = body.to ?? dataset.demoToday
    const from = body.from ?? addDays(to, -6)
    const batch: Batch = {
      batchId: crypto.randomUUID(),
      sourceId,
      publisher: sources.find((s) => s.sourceId === sourceId)?.publisher ?? 'google',
      dateFrom: from,
      dateTo: to,
      status: 'queued',
      received: 0,
      inserted: 0,
      changed: 0,
      unchanged: 0,
      stale: 0,
      duplicate: 0,
      rejected: 0,
      error: null,
      startedAt: null,
      finishedAt: null,
    }
    batches.unshift(batch)
    const source = sources.find((s) => s.sourceId === sourceId)
    if (source) {
      source.lastSyncStatus = 'queued'
      source.lastSyncAt = new Date().toISOString()
    }
    return HttpResponse.json({ batchId: batch.batchId }, { status: 202 })
  }),

  http.get('/api/v1/batches', ({ request }) => {
    const url = new URL(request.url)
    const page = Math.max(1, Number(url.searchParams.get('page') ?? 1))
    const pageSize = Math.min(100, Math.max(1, Number(url.searchParams.get('pageSize') ?? 20)))
    if (currentScenario() === 'none') batchStep()
    return HttpResponse.json({
      items: batches.slice((page - 1) * pageSize, page * pageSize),
      page,
      pageSize,
      total: batches.length,
    })
  }),

  http.get('/api/v1/anomalies', ({ request }) => {
    const filters = filtersFrom(new URL(request.url))
    return guarded(
      () => ({ items: anomaliesFor(filters) }),
      () => ({ items: [] }),
    )()
  }),

  http.get('/api/v1/attribution', ({ request }) => {
    const url = new URL(request.url)
    const model = url.searchParams.get('model') ?? 'last'
    if (!ATTRIBUTION_MODELS.includes(model as AttributionModel)) {
      return problem(400, 'Invalid model', `model must be one of ${ATTRIBUTION_MODELS.join(', ')}`)
    }
    return guarded(
      () => attributionFor(model as AttributionModel),
      () => ({
        ...attributionFor(model as AttributionModel),
        totalConversions: 0,
        totalValue: 0,
        channels: [],
        touchHistogram: [],
      }),
    )()
  }),

  http.post('/api/v1/assistant/query', async ({ request }) => {
    const user = session()
    if (!user) return problem(401, 'Unauthorized', 'Not signed in.')
    if (user.role === 'Viewer') return problem(403, 'Forbidden', 'Viewers cannot use the assistant.')
    const body = (await request.json()) as { question?: string }
    return HttpResponse.json(answerQuestion(body.question ?? ''))
  }),
]

function publisherPoint(publisher: 'google' | 'meta', filters: Filters) {
  const rows = rowsFor({ ...filters, publisher })
  const totals = totalsFor({ ...filters, publisher })
  return {
    publisher,
    impressions: rows.reduce((sum, row) => sum + row.impressions, 0),
    clicks: rows.reduce((sum, row) => sum + row.clicks, 0),
    spend: totals.spend,
    conversions: rows.reduce((sum, row) => sum + row.conversions, 0),
    revenue: totals.revenue,
  }
}
