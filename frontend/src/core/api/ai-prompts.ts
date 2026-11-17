import { api, apiRequest } from './http'

export type AiPromptInputScope = 'Selection' | 'Page' | 'Both'
export type AiPromptOutputType = 'Analysis' | 'TextGeneration' | 'ContentGeneration'
export type AiPromptAccessLevel = 'All' | 'Editors' | 'Admins'

export interface AiPrompt {
  id: string
  name: string
  description: string | null
  icon: string | null
  category: string | null
  systemPrompt: string | null
  userPromptTemplate: string
  inputScope: AiPromptInputScope
  outputType: AiPromptOutputType
  aiModel: string | null
  temperature: number | null
  maxOutputTokens: number | null
  isEnabled: boolean
  sortOrder: number
  accessLevel: AiPromptAccessLevel
  allowOnSelection: boolean
  allowOnPage: boolean
  requiresApplyConfirmation: boolean
  revision: number
  createdAt: string
  updatedAt: string
}

export interface AiPromptWriteRequest {
  name: string
  description: string | null
  icon: string | null
  category: string | null
  systemPrompt: string | null
  userPromptTemplate: string
  inputScope: AiPromptInputScope
  outputType: AiPromptOutputType
  aiModel: string | null
  temperature: number | null
  maxOutputTokens: number | null
  accessLevel: AiPromptAccessLevel
  allowOnSelection: boolean
  allowOnPage: boolean
  requiresApplyConfirmation: boolean
  sortOrder: number
}

const enc = encodeURIComponent

export const aiPromptApi = {
  list: () => api<AiPrompt[]>('GET', '/ai-prompts'),

  adminList: (params?: { q?: string; enabled?: boolean; category?: string; skip?: number; take?: number }) => {
    const qs = new URLSearchParams()
    if (params?.q) qs.set('q', params.q)
    if (params?.enabled !== undefined) qs.set('enabled', String(params.enabled))
    if (params?.category) qs.set('category', params.category)
    if (params?.skip !== undefined) qs.set('skip', String(params.skip))
    if (params?.take !== undefined) qs.set('take', String(params.take))
    const q = qs.toString()
    return api<AiPrompt[]>('GET', `/admin/ai-prompts${q ? `?${q}` : ''}`)
  },

  adminGet: (id: string) => api<AiPrompt>('GET', `/admin/ai-prompts/${enc(id)}`),

  adminCreate: (body: AiPromptWriteRequest) => api<AiPrompt>('POST', '/admin/ai-prompts', body),

  adminUpdate: (id: string, revision: number, body: AiPromptWriteRequest) =>
    apiRequest<AiPrompt>('PUT', `/admin/ai-prompts/${enc(id)}`, body, { ifMatch: `"r${revision}"` }).then((r) => r.data),

  adminEnable: (id: string) => api<AiPrompt>('POST', `/admin/ai-prompts/${enc(id)}/enable`, {}),
  adminDisable: (id: string) => api<AiPrompt>('POST', `/admin/ai-prompts/${enc(id)}/disable`, {}),
  adminDelete: (id: string) => api<void>('DELETE', `/admin/ai-prompts/${enc(id)}`),
}
