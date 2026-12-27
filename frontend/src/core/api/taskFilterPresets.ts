import { api } from './http'
import type { TaskFilterPreset, TaskFilterPresetState } from '@/modules/tasks/taskFilterPresetsStorage'

export interface TaskFilterPresetDto {
  id: string
  name: string
  spaceKey: string | null
  state: TaskFilterPresetState
}

export const taskFilterPresetsApi = {
  list: () => api<TaskFilterPresetDto[]>('GET', '/me/task-filter-presets'),
  put: (body: {
    id?: string
    name: string
    spaceKey: string | null
    filter: TaskFilterPresetState['filter']
    sourceKind: TaskFilterPresetState['sourceKind']
    layout: TaskFilterPresetState['layout']
    showArchived: boolean
  }) => api<TaskFilterPresetDto>('PUT', '/me/task-filter-presets', body),
  remove: (id: string) => api<void>('DELETE', `/me/task-filter-presets/${id}`),
  merge: (presets: TaskFilterPreset[]) =>
    api<{ merged: number }>('PUT', '/me/task-filter-presets/merge', {
      presets: presets.map((p) => ({
        id: p.id,
        name: p.name,
        spaceKey: p.spaceKey,
        filter: p.state.filter,
        sourceKind: p.state.sourceKind,
        layout: p.state.layout,
        showArchived: p.state.showArchived,
      })),
    }),
}