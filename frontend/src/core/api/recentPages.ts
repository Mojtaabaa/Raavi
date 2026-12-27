import { api } from './http'

export interface RecentPageDto {
  id: string
  title: string
  slug: string | null
  spaceKey: string
  spaceName: string
  visitedAt: string
}

export const recentPagesApi = {
  list: () => api<RecentPageDto[]>('GET', '/me/recent-pages'),
  touch: (contentId: string) => api<void>('POST', `/content/${contentId}/recent-visit`),
  merge: (contentIds: string[]) => api<{ merged: number }>('PUT', '/me/recent-pages/merge', { contentIds }),
}