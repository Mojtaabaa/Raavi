import { taskFilterPresetsApi, type TaskFilterPresetDto } from '@/core/api/taskFilterPresets'
import {
  listTaskFilterPresets,
  removeTaskFilterPreset,
  replaceAllTaskFilterPresets,
  upsertTaskFilterPreset,
  type TaskFilterPreset,
} from './taskFilterPresetsStorage'

const migratedKey = (tenantSlug: string | undefined, userId: string | undefined) =>
  tenantSlug && userId ? `raavi.taskFilterPresets.migrated.${tenantSlug}.${userId}` : null

function fromDto(d: TaskFilterPresetDto): TaskFilterPreset {
  return { id: d.id, name: d.name, spaceKey: d.spaceKey, state: d.state }
}

async function fetchFromServer(tenantSlug: string | undefined, userId: string | undefined): Promise<TaskFilterPreset[]> {
  const local = listTaskFilterPresets(tenantSlug, userId)
  const mKey = migratedKey(tenantSlug, userId)
  try {
    if (mKey && typeof localStorage !== 'undefined' && !localStorage.getItem(mKey) && local.length > 0) {
      await taskFilterPresetsApi.merge(local)
      localStorage.setItem(mKey, new Date().toISOString())
    }
    const server = await taskFilterPresetsApi.list()
    const items = server.map(fromDto)
    replaceAllTaskFilterPresets(tenantSlug, userId, items)
    return items
  } catch {
    return local
  }
}

export async function syncTaskFilterPresets(
  tenantSlug: string | undefined,
  userId: string | undefined,
): Promise<TaskFilterPreset[]> {
  return fetchFromServer(tenantSlug, userId)
}

export async function saveTaskFilterPresetRemote(
  tenantSlug: string | undefined,
  userId: string | undefined,
  preset: Omit<TaskFilterPreset, 'id'> & { id?: string },
): Promise<TaskFilterPreset[]> {
  try {
    await taskFilterPresetsApi.put({
      id: preset.id,
      name: preset.name,
      spaceKey: preset.spaceKey,
      filter: preset.state.filter,
      sourceKind: preset.state.sourceKind,
      layout: preset.state.layout,
      showArchived: preset.state.showArchived,
    })
    return fetchFromServer(tenantSlug, userId)
  } catch {
    return upsertTaskFilterPreset(tenantSlug, userId, preset)
  }
}

export async function removeTaskFilterPresetRemote(
  tenantSlug: string | undefined,
  userId: string | undefined,
  id: string,
): Promise<TaskFilterPreset[]> {
  try {
    await taskFilterPresetsApi.remove(id)
  } catch {
    /* local fallback */
  }
  return removeTaskFilterPreset(tenantSlug, userId, id)
}