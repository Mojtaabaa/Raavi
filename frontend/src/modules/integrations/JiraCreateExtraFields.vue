<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import InputText from 'primevue/inputtext'
import Select from 'primevue/select'
import { jiraLinksApi, type JiraFieldMeta } from '@/core/api/integrations'
import CalendarDateInput from '@/app/CalendarDateInput.vue'

const props = defineProps<{
  connectorId: string | null
  projectKey: string | null
  issueTypeId: string | null
}>()

const values = defineModel<Record<string, unknown>>('values', { default: () => ({}) })

const { t } = useI18n()
const fields = ref<JiraFieldMeta[]>([])
const loading = ref(false)
const loadError = ref<string | null>(null)

const HIDDEN = new Set(['summary', 'description', 'project', 'issuetype', 'reporter', 'attachment', 'issuelinks', 'timetracking', 'parent'])

const visible = computed(() =>
  fields.value.filter((f) => {
    if (HIDDEN.has(f.fieldId)) return false
  if (f.required) return true
    if (f.fieldId.startsWith('customfield_')) return true
    return ['priority', 'labels', 'components', 'duedate', 'fixVersions', 'versions', 'environment', 'assignee'].includes(f.fieldId)
  }),
)

async function loadMeta() {
  fields.value = []
  loadError.value = null
  values.value = {}
  if (!props.connectorId || !props.projectKey || !props.issueTypeId) return
  loading.value = true
  try {
    const meta = await jiraLinksApi.createMeta(props.connectorId, props.projectKey, props.issueTypeId)
    fields.value = meta.fields
  } catch (e) {
    loadError.value = e instanceof Error ? e.message : String(e)
  } finally {
    loading.value = false
  }
}

function setField(fieldId: string, v: unknown) {
  values.value = { ...values.value, [fieldId]: v }
}

watch(() => [props.connectorId, props.projectKey, props.issueTypeId] as const, loadMeta, { immediate: true })

defineExpose({ reload: loadMeta })
</script>

<template>
  <section v-if="visible.length || loading" class="extra" :aria-label="t('jiraLinks.extraFieldsTitle')">
    <h3 class="extra-title">{{ t('jiraLinks.extraFieldsTitle') }}</h3>
    <p v-if="loading" class="muted">{{ t('jiraLinks.extraFieldsLoading') }}</p>
    <p v-else-if="loadError" class="muted warn">{{ loadError }}</p>
    <template v-else>
      <label v-for="f in visible" :key="f.fieldId" class="field">
        <span>{{ f.name }}<span v-if="f.required" class="req">*</span></span>
        <Select
          v-if="f.allowedValues?.length"
          :model-value="(values[f.fieldId] as { id: string } | undefined)?.id ?? null"
          :options="f.allowedValues"
          option-label="name"
          option-value="id"
          :placeholder="t('jiraLinks.extraFieldsChoose')"
          class="w-full"
          @update:model-value="(id) => setField(f.fieldId, id ? { id } : undefined)"
        />
        <InputText
          v-else-if="f.fieldId === 'labels'"
          :model-value="(values[f.fieldId] as string) ?? ''"
          class="w-full"
          :placeholder="t('jiraLinks.extraFieldsLabelsHint')"
          @update:model-value="(v) => setField(f.fieldId, v)"
        />
        <CalendarDateInput
          v-else-if="f.fieldId === 'duedate'"
          :model-value="(values[f.fieldId] as string) ?? ''"
          @update:model-value="(v) => setField(f.fieldId, v)"
        />
        <InputText
          v-else-if="f.fieldId === 'assignee'"
          :model-value="(values[f.fieldId] as { name: string } | undefined)?.name ?? ''"
          class="w-full"
          :placeholder="t('jiraLinks.extraFieldsAssigneeHint')"
          @update:model-value="(v) => setField(f.fieldId, v?.trim() ? { name: v.trim() } : undefined)"
        />
        <InputText
          v-else
          :model-value="String(values[f.fieldId] ?? '')"
          class="w-full"
          @update:model-value="(v) => setField(f.fieldId, v)"
        />
      </label>
    </template>
  </section>
</template>

<style scoped>
.extra { display: grid; gap: var(--raavi-space-2); margin-block-start: var(--raavi-space-2); }
.extra-title { margin: 0; font-size: 0.95rem; font-weight: 600; }
.field { display: grid; gap: var(--raavi-space-1); }
.req { color: var(--p-red-500); margin-inline-start: 0.15rem; }
.muted { color: var(--raavi-text-muted); font-size: 0.9rem; }
.warn { color: var(--p-orange-600); }
.w-full { width: 100%; }
</style>