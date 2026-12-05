/** Home dashboard widget visibility (per tenant + user). */
export type HomeWidgetId =
  | 'activityChart'
  | 'myDay'
  | 'spaces'
  | 'favorites'
  | 'recent'
  | 'drafts'
  | 'reviewDue'
  | 'recentActivity'
  | 'captures'
  | 'aiBriefing'

const DEFAULTS: Record<HomeWidgetId, boolean> = {
  activityChart: true,
  myDay: true,
  spaces: true,
  favorites: true,
  recent: true,
  drafts: true,
  reviewDue: true,
  recentActivity: true,
  captures: true,
  aiBriefing: true,
}

function scopeKey(tenantSlug: string | undefined, userId: string | undefined) {
  if (!tenantSlug || !userId) return null
  return `raavi.home.widgets.${tenantSlug}.${userId}`
}

export function loadHomeLayout(tenantSlug: string | undefined, userId: string | undefined): Record<HomeWidgetId, boolean> {
  const key = scopeKey(tenantSlug, userId)
  if (!key || typeof localStorage === 'undefined') return { ...DEFAULTS }
  try {
    const raw = localStorage.getItem(key)
    if (!raw) return { ...DEFAULTS }
    const parsed = JSON.parse(raw) as Partial<Record<HomeWidgetId, boolean>>
    return { ...DEFAULTS, ...parsed }
  } catch {
    return { ...DEFAULTS }
  }
}

export function saveHomeLayout(
  tenantSlug: string | undefined,
  userId: string | undefined,
  layout: Record<HomeWidgetId, boolean>,
) {
  const key = scopeKey(tenantSlug, userId)
  if (!key || typeof localStorage === 'undefined') return
  localStorage.setItem(key, JSON.stringify(layout))
}

export const HOME_WIDGET_IDS: HomeWidgetId[] = [
  'activityChart',
  'myDay',
  'spaces',
  'favorites',
  'recent',
  'drafts',
  'reviewDue',
  'recentActivity',
  'captures',
  'aiBriefing',
]