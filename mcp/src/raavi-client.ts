import { mapHttpError, RaaviMcpError } from './errors.js'

export interface RaaviClientOptions {
  baseUrl: string
  pat: string
  correlationId?: string
  acceptLanguage?: string
}

export class RaaviClient {
  readonly baseUrl: string
  private readonly pat: string
  private readonly correlationId: string
  private readonly acceptLanguage: string

  constructor(options: RaaviClientOptions) {
    this.baseUrl = options.baseUrl.replace(/\/+$/, '')
    this.pat = options.pat
    this.correlationId = options.correlationId ?? crypto.randomUUID()
    this.acceptLanguage = options.acceptLanguage ?? 'fa,en;q=0.9'
  }

  async request<T>(
    method: string,
    path: string,
    body?: unknown,
    headers?: Record<string, string>,
  ): Promise<T> {
    const url = `${this.baseUrl}${path.startsWith('/') ? path : `/${path}`}`
  const init: RequestInit = {
      method,
      headers: {
        Authorization: `Bearer ${this.pat}`,
        Accept: 'application/json',
        'Accept-Language': this.acceptLanguage,
        'X-Correlation-ID': this.correlationId,
        ...(body !== undefined ? { 'Content-Type': 'application/json' } : {}),
        ...headers,
      },
      body: body !== undefined ? JSON.stringify(body) : undefined,
    }
    const res = await fetch(url, init)
    if (res.status === 401 || res.status === 403) {
      const errBody = await tryJson(res)
      throw mapHttpError(res.status, errBody?.code, errBody?.detail ?? errBody?.title)
    }
    if (!res.ok) {
      const errBody = await tryJson(res)
      throw mapHttpError(res.status, errBody?.code, errBody?.detail ?? errBody?.title)
    }
    if (res.status === 204) return undefined as T
    return (await res.json()) as T
  }
}

async function tryJson(res: Response): Promise<{ code?: string; detail?: string; title?: string } | undefined> {
  try {
    return (await res.json()) as { code?: string; detail?: string; title?: string }
  } catch {
    return undefined
  }
}

export function withPatFromHeader(envPat: string, authHeader?: string): string {
  if (authHeader?.startsWith('Bearer ')) {
    const t = authHeader.slice(7).trim()
    if (t) return t
  }
  if (!envPat) throw new RaaviMcpError('AUTHENTICATION_REQUIRED', 'RAAVI_PAT or Authorization Bearer required')
  return envPat
}