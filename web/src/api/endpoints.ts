import { api, unwrap, unwrapResponse } from './client'
import type {
  AnomalyList,
  AppUser,
  AssistantResponse,
  Attribution,
  CreateUserRequest,
  UserList,
  UserListItem,
  AttributionModel,
  BatchList,
  CampaignDetail,
  CampaignList,
  DashboardSummary,
  Histogram,
  Live,
  SourceList,
  Breakdown,
  SyncAccepted,
} from './types'
import type { ReportFilters } from '../lib/dates'

export interface CampaignQuery extends ReportFilters {
  search?: string
  sort?: string
  dir?: 'asc' | 'desc'
  page?: number
  pageSize?: number
}

function reportQuery(filters: Partial<ReportFilters>): Record<string, string> {
  const query: Record<string, string> = {}
  if (filters.from) query.from = filters.from
  if (filters.to) query.to = filters.to
  if (filters.publisher) query.publisher = filters.publisher
  return query
}

const SIGNAL = (signal?: AbortSignal) => (signal ? { signal } : {})

export const endpoints = {
  async login(email: string, password: string): Promise<AppUser> {
    return unwrap(
      await api.POST('/api/v1/auth/login', { body: { email, password } }),
    )
  },

  async logout(): Promise<void> {
    await api.POST('/api/v1/auth/logout')
  },

  async me(signal?: AbortSignal): Promise<AppUser> {
    return unwrap(await api.GET('/api/v1/auth/me', { ...SIGNAL(signal) }))
  },

  async summary(filters: ReportFilters, signal?: AbortSignal): Promise<DashboardSummary> {
    return unwrap(
      await api.GET('/api/v1/dashboard/summary', {
        params: { query: reportQuery(filters) },
        ...SIGNAL(signal),
      }),
    )
  },

  async breakdown(filters: ReportFilters, by: 'device' = 'device', signal?: AbortSignal): Promise<Breakdown> {
    return unwrap(
      await api.GET('/api/v1/dashboard/breakdown', {
        params: { query: { ...reportQuery(filters), by } },
        ...SIGNAL(signal),
      }),
    )
  },

  async histogram(filters: ReportFilters, signal?: AbortSignal): Promise<Histogram> {
    return unwrap(
      await api.GET('/api/v1/dashboard/histogram', {
        params: { query: reportQuery(filters) },
        ...SIGNAL(signal),
      }),
    )
  },

  async live(signal?: AbortSignal): Promise<Live> {
    return unwrap(await api.GET('/api/v1/dashboard/live', { ...SIGNAL(signal) }))
  },

  async campaigns(query: CampaignQuery, signal?: AbortSignal): Promise<CampaignList> {
    const params: Record<string, string | number> = reportQuery(query)
    if (query.search) params.search = query.search
    if (query.sort) params.sort = query.sort
    if (query.dir) params.dir = query.dir
    if (query.page) params.page = query.page
    if (query.pageSize) params.pageSize = query.pageSize
    return unwrap(
      await api.GET('/api/v1/campaigns', { params: { query: params }, ...SIGNAL(signal) }),
    )
  },

  async campaign(id: number, filters: ReportFilters, signal?: AbortSignal): Promise<CampaignDetail> {
    return unwrap(
      await api.GET('/api/v1/campaigns/{id}', {
        params: { path: { id }, query: reportQuery(filters) },
        ...SIGNAL(signal),
      }),
    )
  },

  async exportCsv(query: CampaignQuery): Promise<Response> {
    const params: Record<string, string | number> = reportQuery(query)
    if (query.search) params.search = query.search
    if (query.sort) params.sort = query.sort
    if (query.dir) params.dir = query.dir
    const result = await api.GET('/api/v1/campaigns/export.csv', {
      params: { query: params },
      parseAs: 'blob',
    })
    const res = await unwrapResponse(result)
    return new Response(result.data as Blob, { status: res.status, headers: res.headers })
  },

  async sources(signal?: AbortSignal): Promise<SourceList> {
    return unwrap(await api.GET('/api/v1/sources', { ...SIGNAL(signal) }))
  },

  async batches(page: number, pageSize: number, signal?: AbortSignal): Promise<BatchList> {
    return unwrap(
      await api.GET('/api/v1/batches', {
        params: { query: { page, pageSize } },
        ...SIGNAL(signal),
      }),
    )
  },

  async sync(sourceId: number, from: string, to: string): Promise<SyncAccepted> {
    return unwrap(
      await api.POST('/api/v1/sources/{id}/sync', {
        params: { path: { id: sourceId } },
        body: { from, to },
      }),
    )
  },

  async anomalies(filters: Pick<ReportFilters, 'from' | 'to'>, signal?: AbortSignal): Promise<AnomalyList> {
    return unwrap(
      await api.GET('/api/v1/anomalies', {
        params: { query: { from: filters.from, to: filters.to } },
        ...SIGNAL(signal),
      }),
    )
  },

  async attribution(
    model: AttributionModel,
    filters: Pick<ReportFilters, 'from' | 'to'>,
    signal?: AbortSignal,
  ): Promise<Attribution> {
    return unwrap(
      await api.GET('/api/v1/attribution', {
        params: { query: { model, from: filters.from, to: filters.to } },
        ...SIGNAL(signal),
      }),
    )
  },

  async assistant(question: string): Promise<AssistantResponse> {
    return unwrap(await api.POST('/api/v1/assistant/query', { body: { question } }))
  },

  async users(signal?: AbortSignal): Promise<UserList> {
    return unwrap(await api.GET('/api/v1/users', { ...SIGNAL(signal) }))
  },

  async createUser(body: CreateUserRequest): Promise<UserListItem> {
    return unwrap(await api.POST('/api/v1/users', { body }))
  },
}

