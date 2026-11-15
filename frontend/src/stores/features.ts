import { defineStore } from 'pinia'
import { computed } from 'vue'
import { useHostStore } from '@/stores/host'
import type { RaaviFeatureKey } from '@/core/api/features'

/** Effective workspace features from host context (installation ∩ tenant toggles). */
export const useFeatureStore = defineStore('features', () => {
  const host = useHostStore()

  const map = computed(() => host.tenant?.features ?? {})

  function on(key: RaaviFeatureKey): boolean {
    return map.value[key] !== false
  }

  return { map, on }
})