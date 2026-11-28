import createClient from 'openapi-fetch'
import type { paths } from './schema'
import type { ProblemDetails } from './types'
import { ApiError } from '../lib/errors'

/**
 * The only HTTP client in the app (spec section 7). Pages and components call
 * stores; stores call this typed client; nothing calls fetch directly.
 */
export const api = createClient<paths>({
  credentials: 'same-origin',
  headers: { 'X-Requested-With': 'adledger' },
})

export interface ApiResult<T> {
  data?: T
  error?: unknown
  response: Response
}

function isProblemDetails(value: unknown): value is ProblemDetails {
  return typeof value === 'object' && value !== null && 'status' in value && 'title' in value
}

export async function unwrap<T>(result: ApiResult<T>): Promise<T> {
  if (result.response.ok) {
    if (result.data === undefined) {
      throw new ApiError(result.response.status, null)
    }
    return result.data
  }

  let problem: ProblemDetails | null = isProblemDetails(result.error) ? result.error : null
  if (!problem) {
    try {
      const body: unknown = await result.response.clone().json()
      if (isProblemDetails(body)) problem = body
    } catch {
      problem = null
    }
  }
  throw new ApiError(result.response.status, problem)
}

export async function unwrapResponse(result: ApiResult<unknown>): Promise<Response> {
  if (!result.response.ok) throw new ApiError(result.response.status, isProblemDetails(result.error) ? result.error : null)
  return result.response
}
