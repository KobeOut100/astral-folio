const FORWARDED_RESPONSE_HEADERS = [
  'content-type',
  'x-total-count',
  'x-total-pages',
  'retry-after',
  'www-authenticate',
  'location',
] as const

/**
 * Same-origin bridge to the ASP.NET Core API.
 * Keeps browser authentication, caching and SSR simple without changing the API's CORS policy.
 */
export default defineEventHandler(async (event) => {
  const config = useRuntimeConfig(event)
  const apiBase = String(config.apiBase).replace(/\/+$/, '')
  const incoming = getRequestURL(event)
  const target = `${apiBase}${incoming.pathname}${incoming.search}`
  const method = event.method.toUpperCase()

  const headers: Record<string, string> = {
    accept: getHeader(event, 'accept') || 'application/json',
  }
  const authorization = getHeader(event, 'authorization')
  if (authorization) headers.authorization = authorization
  const contentType = getHeader(event, 'content-type')
  if (contentType) headers['content-type'] = contentType
  const acceptLanguage = getHeader(event, 'accept-language')
  if (acceptLanguage) headers['accept-language'] = acceptLanguage

  let body: Uint8Array | undefined
  if (method !== 'GET' && method !== 'HEAD') {
    body = await readRawBody(event, false) as Uint8Array | undefined
  }

  let upstream: Response
  try {
    upstream = await fetch(target, {
      method,
      headers,
      body: body ? new Uint8Array(body) : undefined,
      redirect: 'manual',
    })
  } catch {
    throw createError({
      statusCode: 502,
      statusMessage: 'Bad Gateway',
      message: '无法连接后端 API 服务，请稍后重试。',
    })
  }

  setResponseStatus(event, upstream.status)
  for (const name of FORWARDED_RESPONSE_HEADERS) {
    const value = upstream.headers.get(name)
    if (value) setResponseHeader(event, name, value)
  }

  if (upstream.status === 204 || upstream.status === 304 || method === 'HEAD') return null
  return new Uint8Array(await upstream.arrayBuffer())
})
