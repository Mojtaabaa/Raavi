export type ErrorCategory =
  | 'AUTHENTICATION_REQUIRED'
  | 'ACCESS_DENIED'
  | 'RESOURCE_NOT_FOUND'
  | 'VALIDATION_ERROR'
  | 'CONFLICT'
  | 'APPROVAL_REQUIRED'
  | 'APPROVAL_EXPIRED'
  | 'RATE_LIMITED'
  | 'OPERATION_CANCELLED'
  | 'INTERNAL_ERROR'

export class RaaviMcpError extends Error {
  readonly category: ErrorCategory
  readonly status?: number
  readonly code?: string

  constructor(category: ErrorCategory, message: string, status?: number, code?: string) {
    super(message)
    this.name = 'RaaviMcpError'
    this.category = category
    this.status = status
    this.code = code
  }
}

export function mapHttpError(status: number, code?: string, detail?: string): RaaviMcpError {
  const msg = detail ?? `Request failed with status ${status}`
  if (status === 401) return new RaaviMcpError('AUTHENTICATION_REQUIRED', msg, status, code)
  if (status === 403) return new RaaviMcpError('ACCESS_DENIED', msg, status, code)
  if (status === 404) return new RaaviMcpError('RESOURCE_NOT_FOUND', msg, status, code)
  if (status === 409 || status === 412) return new RaaviMcpError('CONFLICT', msg, status, code)
  if (status === 429) return new RaaviMcpError('RATE_LIMITED', msg, status, code)
  if (status >= 400 && status < 500) return new RaaviMcpError('VALIDATION_ERROR', msg, status, code)
  return new RaaviMcpError('INTERNAL_ERROR', msg, status, code)
}

export function toolErrorText(err: unknown): string {
  if (err instanceof RaaviMcpError) {
    return `[${err.category}] ${err.message}`
  }
  if (err instanceof Error) return `[INTERNAL_ERROR] ${err.message}`
  return '[INTERNAL_ERROR] Unknown error'
}