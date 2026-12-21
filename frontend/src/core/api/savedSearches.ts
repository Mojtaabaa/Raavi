import { api } from './http'

export interface SavedSearchQuery {
  mode?: 'search' | 'ask'
  q?: string
  space?: string | null
  tags?: string | null
  tagMode?: 'any' | 'all'
  includeDescendants?: boolean
  classification?: string | null
  lifecycle?: string | null
  reviewDue?: boolean
  relationshipType?: string | null
  ownedByMe?: boolean
  reviewOwnerMe?: boolean
  scope?: 'all' | 'pages' | 'tasks'
  taskCategory?: string | null
}

export interface SavedSearchDto {
  id: string
  name: string
  query: SavedSearchQuery
  createdAt: string
  updatedAt: string
}

export const savedSearchesApi = {
  list: () => api<SavedSearchDto[]>('GET', '/me/saved-searches'),
  put: (body: { id?: string | null; name: string; query: SavedSearchQuery }) =>
    api<SavedSearchDto>('PUT', '/me/saved-searches', body),
  remove: (id: string) => api<void>('DELETE', `/me/saved-searches/${id}`),
}