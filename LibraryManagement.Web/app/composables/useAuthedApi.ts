import { ApiError, authHeaders, rawRequest, request } from '~/utils/api'
import type { ApiRequestOptions, ApiResponse } from '~/utils/api'

export function useAuthedApi() {
  const auth = useAuth()

  function requireToken(): string {
    const token = auth.session.value?.token
    if (!token) throw new ApiError(401, { detail: '请先登录后再继续。' })
    return token
  }

  function withAuth(options: ApiRequestOptions): ApiRequestOptions {
    return {
      ...options,
      headers: {
        ...options.headers,
        ...authHeaders(requireToken()),
      },
    }
  }

  async function get<T>(url: string, options: ApiRequestOptions = {}): Promise<T> {
    return request<T>(url, withAuth({ ...options, method: 'GET' }))
  }

  async function getRaw<T>(url: string, options: ApiRequestOptions = {}): Promise<ApiResponse<T>> {
    return rawRequest<T>(url, withAuth({ ...options, method: 'GET' }))
  }

  /** Public catalog reads must work before the visitor signs in. */
  async function getPublic<T>(url: string, options: ApiRequestOptions = {}): Promise<T> {
    return request<T>(url, { ...options, method: 'GET' })
  }

  async function getRawPublic<T>(url: string, options: ApiRequestOptions = {}): Promise<ApiResponse<T>> {
    return rawRequest<T>(url, { ...options, method: 'GET' })
  }

  async function post<T>(url: string, body?: unknown, options: ApiRequestOptions = {}): Promise<T> {
    return request<T>(url, withAuth({ ...options, method: 'POST', body }))
  }

  async function patch<T>(url: string, body?: unknown, options: ApiRequestOptions = {}): Promise<T> {
    return request<T>(url, withAuth({ ...options, method: 'PATCH', body }))
  }

  return { get, getRaw, getPublic, getRawPublic, post, patch }
}
