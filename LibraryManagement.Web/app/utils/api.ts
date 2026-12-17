import type { ApiProblem } from '~/types/library'

export type ApiQuery = Record<string, string | number | boolean | undefined | null>

export interface ApiRequestOptions {
  method?: 'GET' | 'POST' | 'PUT' | 'PATCH' | 'DELETE'
  query?: ApiQuery
  body?: unknown
  headers?: Record<string, string>
}

export interface ApiResponse<T> {
  data: T
  headers: Headers
  status: number
}

export class ApiError extends Error {
  readonly status: number
  readonly payload: ApiProblem | null

  constructor(status: number, payload: ApiProblem | null, fallback = '请求未能完成，请稍后重试。') {
    super(
      payload?.detail
      || (typeof payload?.message === 'string' ? payload.message : undefined)
      || payload?.title
      || fallback,
    )
    this.name = 'ApiError'
    this.status = status
    this.payload = payload
  }
}

function cleanQuery(query?: ApiQuery): Record<string, string | number | boolean> | undefined {
  if (!query) return undefined
  const result: Record<string, string | number | boolean> = {}
  for (const [key, value] of Object.entries(query)) {
    if (value !== undefined && value !== null && value !== '') result[key] = value
  }
  return result
}

export function toApiError(error: unknown): ApiError {
  if (error instanceof ApiError) return error

  const candidate = error as {
    statusCode?: number
    status?: number
    data?: unknown
    response?: { status?: number; _data?: unknown }
  }
  const status = candidate?.response?.status ?? candidate?.statusCode ?? candidate?.status ?? 0
  const rawPayload = candidate?.response?._data ?? candidate?.data ?? null
  const payload = rawPayload && typeof rawPayload === 'object' && !Array.isArray(rawPayload)
    ? rawPayload as ApiProblem
    : null

  return new ApiError(status, payload)
}

export async function rawRequest<T>(url: string, options: ApiRequestOptions = {}): Promise<ApiResponse<T>> {
  try {
    const response = await $fetch.raw<T>(url, {
      method: options.method ?? 'GET',
      query: cleanQuery(options.query),
      body: options.body as Record<string, unknown> | undefined,
      headers: options.headers,
    })
    return {
      data: response._data as T,
      headers: response.headers,
      status: response.status,
    }
  } catch (error) {
    throw toApiError(error)
  }
}

export async function request<T>(url: string, options: ApiRequestOptions = {}): Promise<T> {
  const response = await rawRequest<T>(url, options)
  return response.data
}

export function authHeaders(token: string): Record<string, string> {
  return { Authorization: `Bearer ${token}` }
}

export function validationMessages(error: unknown): string[] {
  const normalized = toApiError(error)
  const messages: string[] = []
  if (normalized.payload?.errors && typeof normalized.payload.errors === 'object') {
    for (const values of Object.values(normalized.payload.errors)) {
      if (Array.isArray(values)) messages.push(...values.filter((value): value is string => typeof value === 'string'))
    }
  }
  if (messages.length === 0 && normalized.message) messages.push(normalized.message)
  return [...new Set(messages)]
}

export function apiErrorMessage(error: unknown, fallback = '操作未能完成，请稍后重试。'): string {
  const normalized = toApiError(error)
  if (normalized.status === 0) return '暂时无法连接服务，请检查网络或确认后端已启动。'
  if (normalized.payload?.detail) return normalized.payload.detail
  if (normalized.payload?.title) return normalized.payload.title
  return fallback
}
