import { api } from './http'

export interface FavoritePageDto {
  id: string
  title: string
  slug: string | null
  spaceKey: string
  spaceName: string
  favoritedAt: string
}

export interface FavoriteWhiteboardDto {
  id: string
  title: string
  spaceKey: string
  spaceName: string
  favoritedAt: string
}

export interface MeFavoritesDto {
  pages: FavoritePageDto[]
  whiteboards: FavoriteWhiteboardDto[]
}

export const pageFavoriteApi = {
  hub: () => api<MeFavoritesDto>('GET', '/me/favorites'),
  list: () => api<FavoritePageDto[]>('GET', '/me/favorite-pages'),
  set: (contentId: string, on = true) =>
    api<{ favorited: boolean }>('PUT', `/content/${contentId}/favorite${on ? '' : '?on=false'}`),
  remove: (contentId: string) => api<{ favorited: boolean }>('DELETE', `/content/${contentId}/favorite`),
  merge: (contentIds: string[]) => api<{ merged: number }>('PUT', '/me/favorite-pages/merge', { contentIds }),
}