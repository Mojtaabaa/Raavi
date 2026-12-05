import { api } from '@/core/api/http'

export type AgentOperation = {
  id: string
  channel: string
  clientId?: string | null
  operationType: string
  status: string
  summary: string
  preview: unknown
  createdAt: string
  expiresAt: string
  approvedAt?: string | null
  rejectedAt?: string | null
  committedAt?: string | null
  cancelledAt?: string | null
  errorCode?: string | null
  result?: unknown
}

export type AgentOperationList = {
  items: AgentOperation[]
  total: number
}

export type AgentOperationAnalytics = {
  days: number
  totalOperations: number
  byStatus: Record<string, number>
  byChannel: Record<string, number>
  byOperationType: { operationType: string; count: number }[]
}

export type McpGatewayStatus = {
  configured: boolean
  reachable: boolean
  httpStatus: number | null
  product: string | null
  version: string | null
  detail: string | null
}

export const agentOperationsApi = {
  list: (status?: string, skip = 0, take = 50) =>
    api<AgentOperationList>('GET', `/agent-operations?${new URLSearchParams({
      ...(status ? { status } : {}),
      skip: String(skip),
      take: String(take),
    }).toString()}`),
  get: (id: string) => api<AgentOperation>('GET', `/agent-operations/${id}`),
  approve: (id: string, note?: string) => api<AgentOperation>('POST', `/agent-operations/${id}/approve`, { note: note ?? null }),
  reject: (id: string, reason?: string) => api<AgentOperation>('POST', `/agent-operations/${id}/reject`, { reason: reason ?? null }),
  cancel: (id: string) => api<AgentOperation>('POST', `/agent-operations/${id}/cancel`, {}),
  adminSummary: (days = 30) => api<AgentOperationAnalytics>('GET', `/admin/agent-operations/summary?days=${days}`),
  mcpGatewayStatus: () => api<McpGatewayStatus>('GET', `/admin/mcp/gateway-status`),
}