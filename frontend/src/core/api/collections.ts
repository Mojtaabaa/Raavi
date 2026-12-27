import { api } from './http'

export interface CollectionSummary {
  id: string
  name: string
  itemCount: number
  updatedAt: string
  sharedWithMe?: boolean
  ownerDisplayName?: string | null
}

export interface CollectionShare {
  subjectType: 'user' | 'group'
  subjectId: string
  displayName: string
}

export interface CollectionItem {
  id: string
  kind: 'page' | 'whiteboard'
  targetId: string
  title: string
  spaceKey: string
  sortOrder: number
}

export interface CollectionDetail extends CollectionSummary {
  items: CollectionItem[]
  canEdit: boolean
}

export const collectionsApi = {
  list: () => api<CollectionSummary[]>('GET', '/me/collections'),
  create: (name: string) => api<CollectionSummary>('POST', '/me/collections', { name }),
  get: (id: string) => api<CollectionDetail>('GET', `/me/collections/${id}`),
  rename: (id: string, name: string) => api<CollectionSummary>('PUT', `/me/collections/${id}`, { name }),
  remove: (id: string) => api<void>('DELETE', `/me/collections/${id}`),
  addItem: (collectionId: string, kind: 'page' | 'whiteboard', targetId: string) =>
    api<CollectionItem>('POST', `/me/collections/${collectionId}/items`, { kind, targetId }),
  removeItem: (collectionId: string, itemId: string) => api<void>('DELETE', `/me/collections/${collectionId}/items/${itemId}`),
  listShares: (id: string) => api<CollectionShare[]>('GET', `/me/collections/${id}/shares`),
  setShares: (id: string, userIds: string[], groupIds: string[] = []) =>
    api<CollectionShare[]>('PUT', `/me/collections/${id}/shares`, { userIds, groupIds }),
}