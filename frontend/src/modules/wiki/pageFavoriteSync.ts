import { pageFavoriteApi, type FavoritePageDto, type FavoriteWhiteboardDto } from '@/core/api/pageFavorites'
import {
  isFavoritePage,
  listFavoritePages,
  removeFavoritePage,
  toggleFavoritePage,
  writeFavoritePages,
  type PinnedPage,
} from './pagePinsStorage'

const migratedKey = (tenantSlug: string | undefined, userId: string | undefined) =>
  tenantSlug && userId ? `raavi.favorites.migrated.${tenantSlug}.${userId}` : null

let syncScope: string | null = null
let syncDone = false

function fromDto(d: FavoritePageDto): PinnedPage {
  return {
    id: d.id,
    spaceKey: d.spaceKey,
    title: d.title,
    slug: d.slug ?? undefined,
  }
}

function resetSession(tenantSlug: string | undefined, userId: string | undefined) {
  const scope = migratedKey(tenantSlug, userId)
  if (scope !== syncScope) {
    syncScope = scope
    syncDone = false
  }
}

async function fetchHubFromServer(
  tenantSlug: string | undefined,
  userId: string | undefined,
): Promise<{ pages: PinnedPage[]; whiteboards: FavoriteWhiteboardDto[] }> {
  const local = listFavoritePages(tenantSlug, userId)
  const mKey = migratedKey(tenantSlug, userId)
  try {
    if (mKey && typeof localStorage !== 'undefined' && !localStorage.getItem(mKey) && local.length > 0) {
      await pageFavoriteApi.merge(local.map((p) => p.id))
      localStorage.setItem(mKey, new Date().toISOString())
    }
    const hub = await pageFavoriteApi.hub()
    const pages = hub.pages.map(fromDto)
    writeFavoritePages(tenantSlug, userId, pages)
    return { pages, whiteboards: hub.whiteboards }
  } catch {
    return { pages: local, whiteboards: [] }
  }
}

/** Load server favorites, one-time upload from localStorage, keep local cache in sync. */
export async function syncFavoritePages(
  tenantSlug: string | undefined,
  userId: string | undefined,
): Promise<PinnedPage[]> {
  const { pages } = await fetchHubFromServer(tenantSlug, userId)
  return pages
}

export async function loadMeFavorites(
  tenantSlug: string | undefined,
  userId: string | undefined,
): Promise<{ pages: PinnedPage[]; whiteboards: FavoriteWhiteboardDto[] }> {
  return fetchHubFromServer(tenantSlug, userId)
}

export async function ensureFavoritePagesSynced(
  tenantSlug: string | undefined,
  userId: string | undefined,
): Promise<PinnedPage[]> {
  resetSession(tenantSlug, userId)
  if (syncDone) {
    return listFavoritePages(tenantSlug, userId)
  }
  const list = await syncFavoritePages(tenantSlug, userId)
  syncDone = true
  return list
}

function applyLocalFavorite(
  tenantSlug: string | undefined,
  userId: string | undefined,
  page: Omit<PinnedPage, 'visitedAt'>,
  favorited: boolean,
) {
  if (favorited && !isFavoritePage(tenantSlug, userId, page.id)) {
    toggleFavoritePage(tenantSlug, userId, page)
  } else if (!favorited && isFavoritePage(tenantSlug, userId, page.id)) {
    removeFavoritePage(tenantSlug, userId, page.id)
  }
}

export async function toggleFavoritePageRemote(
  tenantSlug: string | undefined,
  userId: string | undefined,
  page: Omit<PinnedPage, 'visitedAt'>,
): Promise<boolean> {
  const was = isFavoritePage(tenantSlug, userId, page.id)
  try {
    const res = was ? await pageFavoriteApi.remove(page.id) : await pageFavoriteApi.set(page.id)
    applyLocalFavorite(tenantSlug, userId, page, res.favorited)
    return res.favorited
  } catch {
    return toggleFavoritePage(tenantSlug, userId, page)
  }
}

export async function removeFavoritePageRemote(
  tenantSlug: string | undefined,
  userId: string | undefined,
  contentId: string,
) {
  try {
    await pageFavoriteApi.remove(contentId)
  } catch {
    /* keep local change */
  }
  removeFavoritePage(tenantSlug, userId, contentId)
}