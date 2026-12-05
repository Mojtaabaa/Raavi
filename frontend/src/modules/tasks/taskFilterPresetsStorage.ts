export type TaskFilterPresetState = {
  filter: 'Open' | 'Done' | 'All'
  sourceKind: 'Native' | 'Jira' | 'All'
  showArchived: boolean
  layout: 'list' | 'board' | 'timeline' | 'workload' | 'analytics'
}

export interface TaskFilterPreset {
  id: string
  name: string
  spaceKey: string | null
  state: TaskFilterPresetState
}

const KEY = 'raavi.taskFilterPresets.v1'

function storageKey(tenantSlug: string | undefined, userId: string | undefined): string | null {
  if (!tenantSlug || !userId) return null
  return `${KEY}:${tenantSlug}:${userId}`
}

export function listTaskFilterPresets(tenantSlug: string | undefined, userId: string | undefined): TaskFilterPreset[] {
  const k = storageKey(tenantSlug, userId)
  if (!k) return []
  try {
    const raw = localStorage.getItem(k)
    if (!raw) return []
    const parsed = JSON.parse(raw) as TaskFilterPreset[]
    return Array.isArray(parsed) ? parsed : []
  } catch {
    return []
  }
}

function saveAll(tenantSlug: string | undefined, userId: string | undefined, presets: TaskFilterPreset[]) {
  const k = storageKey(tenantSlug, userId)
  if (!k) return
  localStorage.setItem(k, JSON.stringify(presets))
}

export function upsertTaskFilterPreset(
  tenantSlug: string | undefined,
  userId: string | undefined,
  preset: Omit<TaskFilterPreset, 'id'> & { id?: string },
): TaskFilterPreset[] {
  const all = listTaskFilterPresets(tenantSlug, userId)
  const id = preset.id ?? crypto.randomUUID()
  const next: TaskFilterPreset = { ...preset, id }
  const scoped = all.filter((p) => p.spaceKey !== next.spaceKey || p.id !== next.id)
  scoped.push(next)
  scoped.sort((a, b) => a.name.localeCompare(b.name))
  saveAll(tenantSlug, userId, scoped)
  return scoped
}

export function removeTaskFilterPreset(tenantSlug: string | undefined, userId: string | undefined, id: string) {
  const all = listTaskFilterPresets(tenantSlug, userId).filter((p) => p.id !== id)
  saveAll(tenantSlug, userId, all)
  return all
}

function sameSpace(a: string | null | undefined, b: string | null | undefined) {
  const na = a?.toUpperCase() ?? null
  const nb = b?.toUpperCase() ?? null
  return na === nb
}

export function replaceAllTaskFilterPresets(
  tenantSlug: string | undefined,
  userId: string | undefined,
  presets: TaskFilterPreset[],
) {
  saveAll(tenantSlug, userId, presets)
}

export function presetsForSpace(
  tenantSlug: string | undefined,
  userId: string | undefined,
  spaceKey: string | null,
): TaskFilterPreset[] {
  return listTaskFilterPresets(tenantSlug, userId).filter((p) => sameSpace(p.spaceKey, spaceKey))
}