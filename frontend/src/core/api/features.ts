import { api } from './http'

export type RaaviFeatureKey =
  | 'Wiki'
  | 'Whiteboards'
  | 'Slides'
  | 'Databases'
  | 'Calendar'
  | 'Tasks'
  | 'Workflows'
  | 'AI'
  | 'Collaboration'
  | 'Automation'
  | 'ConfluenceImport'

export interface TenantFeatureSettings {
  global: Record<string, boolean>
  effective: Record<string, boolean>
  disabled: string[]
}

export const featuresApi = {
  settings: () => api<TenantFeatureSettings>('GET', '/tenant/features'),
  save: (disabled: string[]) => api<TenantFeatureSettings>('PUT', '/tenant/features', { disabled }),
}