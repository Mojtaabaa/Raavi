import { api } from '@/core/api/http'

export interface HandoffProvider {
  id: string
  name: string
  displayName: string
  description: string | null
  baseUrl: string
  icon: string | null
  isEnabled: boolean
  sortOrder: number
  isDefault: boolean
  openMode: string
  isInstallationDefault: boolean
}

export interface HandoffConfig {
  maxContentLength: number
}

export interface HandoffUserPreference {
  preferredProviderId: string | null
  lastProviderId: string | null
  defaultPrompt: string | null
  confirmBeforeTransfer: boolean
}

export const handoffApi = {
  providers: () => api<HandoffProvider[]>('GET', '/handoff/providers'),
  config: () => api<HandoffConfig>('GET', '/handoff/config'),
  preferences: () => api<HandoffUserPreference>('GET', '/handoff/preferences'),
  updatePreferences: (body: Partial<HandoffUserPreference>) => api<HandoffUserPreference>('PUT', '/handoff/preferences', body),
  adminList: () => api<HandoffProvider[]>('GET', '/handoff/admin/providers'),
  adminCreate: (body: UpsertHandoffProvider) => api<HandoffProvider>('POST', '/handoff/admin/providers', body),
  adminUpdate: (id: string, body: UpsertHandoffProvider) => api<HandoffProvider>('PUT', `/handoff/admin/providers/${encodeURIComponent(id)}`, body),
  adminReorder: (body: { orderedIds: string[] }) => api<{ updated: number }>('PUT', '/handoff/admin/providers/reorder', body),
  adminDelete: (id: string) => api<void>('DELETE', `/handoff/admin/providers/${encodeURIComponent(id)}`),
}

export interface UpsertHandoffProvider {
  name: string
  displayName: string
  description?: string | null
  baseUrl: string
  icon?: string | null
  isEnabled: boolean
  sortOrder?: number
  isDefault: boolean
  openMode?: 'NewTab'
}