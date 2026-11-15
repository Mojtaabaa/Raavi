<script setup lang="ts">
import { computed, onMounted, ref } from 'vue'
import { useI18n } from 'vue-i18n'
import { useToast } from 'primevue/usetoast'
import Button from 'primevue/button'
import Checkbox from 'primevue/checkbox'
import { featuresApi, type TenantFeatureSettings, type RaaviFeatureKey } from '@/core/api/features'
import { errorMessage } from '@/core/api/errors'
import { useHostStore } from '@/stores/host'

const MANAGEABLE: RaaviFeatureKey[] = ['Wiki', 'Whiteboards', 'Slides', 'Databases', 'Calendar', 'Tasks', 'Workflows']

const { t, te } = useI18n()
const toast = useToast()
const host = useHostStore()

const settings = ref<TenantFeatureSettings | null>(null)
const disabled = ref<Set<string>>(new Set())
const saving = ref(false)

const rows = computed(() =>
  MANAGEABLE.map((key) => ({
    key,
    label: te(`features.${key}`) ? t(`features.${key}`) : key,
    globalOn: settings.value?.global[key] ?? false,
    locked: !(settings.value?.global[key] ?? false),
  })),
)

onMounted(async () => {
  try {
    settings.value = await featuresApi.settings()
    disabled.value = new Set(settings.value.disabled)
  } catch (e) {
    toast.add({ severity: 'error', summary: errorMessage(e, t, te), life: 6000 })
  }
})

function toggle(key: string, enabled: boolean) {
  if (!settings.value?.global[key]) return
  const set = new Set(disabled.value)
  if (enabled) set.delete(key)
  else set.add(key)
  disabled.value = set
}

async function save() {
  saving.value = true
  try {
    settings.value = await featuresApi.save([...disabled.value])
    disabled.value = new Set(settings.value.disabled)
    await host.load()
    toast.add({ severity: 'success', summary: t('features.saved'), life: 2500 })
  } catch (e) {
    toast.add({ severity: 'error', summary: errorMessage(e, t, te), life: 6000 })
  } finally {
    saving.value = false
  }
}
</script>

<template>
  <section class="features-admin" data-testid="feature-settings">
    <h1>{{ t('features.title') }}</h1>
    <p class="muted">{{ t('features.hint') }}</p>
    <ul v-if="settings" class="list">
      <li v-for="row in rows" :key="row.key" class="row" :data-testid="`feature-row-${row.key}`">
        <label>
          <Checkbox
            :model-value="!disabled.has(row.key)"
            binary
            :disabled="row.locked"
            :input-id="`feat-${row.key}`"
            @update:model-value="(v: boolean) => toggle(row.key, v)"
          />
          <span>{{ row.label }}</span>
        </label>
        <span v-if="row.locked" class="muted">{{ t('features.installOff') }}</span>
      </li>
    </ul>
    <Button type="button" :label="t('common.save')" :loading="saving" data-testid="feature-save" @click="save" />
  </section>
</template>

<style scoped>
.features-admin { display: grid; gap: var(--raavi-space-3); max-inline-size: 36rem; }
.muted { color: var(--raavi-text-muted); font-size: 0.9rem; }
.list { list-style: none; margin: 0; padding: 0; display: grid; gap: var(--raavi-space-2); }
.row label { display: flex; gap: var(--raavi-space-2); align-items: center; }
</style>