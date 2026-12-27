import { recentPagesApi, type RecentPageDto } from '@/core/api/recentPages'
import { listRecentPages, recordRecentPage, type PinnedPage } from './pagePinsStorage'

const migratedKey = (tenantSlug: string | undefined, userId: string | undefined) =>
  tenantSlug && userId ? `raavi.recent.migrated.${tenantSlug}.${userId}` : null

function fromDto(d: RecentPageDto): PinnedPage {
  return {
    id: d.id,
    spaceKey: d.spaceKey,
    title: d.title,
    slug: d.slug ?? undefined,
    visitedAt: d.visitedAt,
  }
}

function writeRecentPages(tenantSlug: string | undefined, userId: string | undefined, pages: PinnedPage[]) {
  const key = tenantSlug && userId ? `raavi.pages.${tenantSlug}.${userId}` : null
  if (!key || typeof localStorage === 'undefined') return
  localStorage.setItem(`${key}.recent`, JSON.stringify(pages.slice(0, 12)))
}

export async function syncRecentPages(
  tenantSlug: string | undefined,
  userId: string | undefined,
): Promise<PinnedPage[]> {
  const local = listRecentPages(tenantSlug, userId)
  const mKey = migratedKey(tenantSlug, userId)
  try {
    if (mKey && typeof localStorage !== 'undefined' && !localStorage.getItem(mKey) && local.length > 0) {
      await recentPagesApi.merge(local.map((p) => p.id))
      localStorage.setItem(mKey, new Date().toISOString())
    }
    const server = await recentPagesApi.list()
    const pages = server.map(fromDto)
    writeRecentPages(tenantSlug, userId, pages)
    return pages
  } catch {
    return local
  }
}

export async function touchRecentPageRemote(
  tenantSlug: string | undefined,
  userId: string | undefined,
  page: Omit<PinnedPage, 'visitedAt'>,
) {
  recordRecentPage(tenantSlug, userId, page)
  try {
    await recentPagesApi.touch(page.id)
  } catch {
    /* local only */
  }
}