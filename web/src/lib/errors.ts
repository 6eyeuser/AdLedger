import type { ProblemDetails } from '../api/types'

export class ApiError extends Error {
  readonly status: number
  readonly traceId: string | null
  readonly title: string

  constructor(status: number, problem: ProblemDetails | null) {
    super(problem?.detail ?? problem?.title ?? `Request failed with status ${status}`)
    this.name = 'ApiError'
    this.status = status
    this.traceId = problem?.traceId ?? null
    this.title = problem?.title ?? 'Request failed'
  }
}

export interface ErrorState {
  title: string
  message: string
  traceId: string | null
  canRetry: boolean
}

export function toErrorState(error: unknown): ErrorState {
  if (error instanceof ApiError) {
    switch (error.status) {
      case 401:
        return { title: 'Session expired', message: 'Sign in again to continue.', traceId: null, canRetry: false }
      case 403:
        return {
          title: 'Not permitted',
          message: 'Your role does not allow this action.',
          traceId: null,
          canRetry: false,
        }
      case 404:
        return { title: 'Not found', message: 'That record is not available for your account.', traceId: null, canRetry: false }
      case 429:
        return { title: 'Too many requests', message: 'Try again in a minute.', traceId: null, canRetry: true }
      default:
        return {
          title: 'Something went wrong',
          message: error.status >= 500 ? 'The server could not complete the request.' : error.message,
          traceId: error.traceId,
          canRetry: true,
        }
    }
  }
  const message = error instanceof Error ? error.message : 'Unexpected error'
  return { title: 'Could not load', message, traceId: null, canRetry: true }
}
