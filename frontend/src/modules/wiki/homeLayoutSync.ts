import { homeLayoutApi } from '@/core/api/homeLayout'
import { HOME_WIDGET_IDS, loadHomeLayout, saveHomeLayout, type HomeWidgetId } from './homeLayoutStorage'

const migratedKey = (tenantSlug: string | undefined, userId: string | undefined) =>
  tenantSlug && userId ? `raavi.home.migrated.${tenantSlug}.${userId}` : null

function fromServer(
  tenantSlug: string | undefined,
  userId: string | undefined,
  widgets: Record<string, boolean>,
): Record<HomeWidgetId, boolean> {
  const base = loadHomeLayout(tenantSlug, userId)
  for (const id of HOME_WIDGET_IDS) {
    if (typeof widgets[id] === 'boolean') {
      base[id] = widgets[id]
    }
  }
  return base
}

/** Load server layout, one-time upload from localStorage, keep local cache in sync. */
export async function syncHomeLayout(
  tenantSlug: string | undefined,
  userId: string | undefined,
): Promise<Record<HomeWidgetId, boolean>> {
  const local = loadHomeLayout(tenantSlug, userId)
  const mKey = migratedKey(tenantSlug, userId)
  try {
    if (mKey && typeof localStorage !== 'undefined' && !localStorage.getItem(mKey)) {
      const hasLocal = tenantSlug && userId && localStorage.getItem(`raavi.home.widgets.${tenantSlug}.${userId}`)
      if (hasLocal) {
        await homeLayoutApi.merge(local)
        localStorage.setItem(mKey, new Date().toISOString())
      }
    }
    const res = await homeLayoutApi.get()
    const layout = fromServer(tenantSlug, userId, res.widgets)
    saveHomeLayout(tenantSlug, userId, layout)
    return layout
  } catch {
    return local
  }
}

export async function saveHomeLayoutRemote(
  tenantSlug: string | undefined,
  userId: string | undefined,
  layout: Record<HomeWidgetId, boolean>,
): Promise<Record<HomeWidgetId, boolean>> {
  saveHomeLayout(tenantSlug, userId, layout)
  try {
    const res = await homeLayoutApi.put(layout)
    const merged = fromServer(tenantSlug, userId, res.widgets)
    saveHomeLayout(tenantSlug, userId, merged)
    return merged
  } catch {
    return layout
  }
}