<script setup lang="ts">
import { computed, onMounted, ref, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import { useToast } from 'primevue/usetoast'
import Button from 'primevue/button'
import InputText from 'primevue/inputtext'
import Checkbox from 'primevue/checkbox'
import CalendarDateInput from '@/app/CalendarDateInput.vue'
import { wikiApi, type ContentCustomFields } from '@/core/api/wiki'
import type { CellValue, DbColumn } from '@/core/api/databases'
import { errorMessage } from '@/core/api/errors'

const props = defineProps<{ contentId: string; canEdit: boolean }>()

const { t, te } = useI18n()
const toast = useToast()

const loaded = ref<ContentCustomFields | null>(null)
const etag = ref<string | null>(null)
const values = ref<Record<string, CellValue>>({})
const busy = ref(false)

const fields = computed(() => loaded.value?.fields ?? [])
const show = computed(() => fields.value.length > 0)

const fail = (e: unknown) => toast.add({ severity: 'error', summary: errorMessage(e, t, te), life: 8000 })

function optionLabel(col: DbColumn, v: CellValue | undefined) {
  return col.options.find((o) => o.id === v)?.label ?? ''
}

async function load() {
  busy.value = true
  try {
    const r = await wikiApi.contentCustomFields(props.contentId)
    loaded.value = r.value
    etag.value = r.etag
    values.value = { ...r.value.values }
  } catch {
    loaded.value = null
  } finally {
    busy.value = false
  }
}

onMounted(() => void load())
watch(() => props.contentId, () => void load())

async function save() {
  if (!props.canEdit) return
  busy.value = true
  try {
    const r = await wikiApi.updateContentCustomFields(props.contentId, etag.value, { values: values.value })
    loaded.value = r.value
    etag.value = r.etag
    values.value = { ...r.value.values }
    toast.add({ severity: 'success', summary: t('wiki.pageFields.saved'), life: 2500 })
  } catch (e) {
    fail(e)
  } finally {
    busy.value = false
  }
}

function displayValue(col: DbColumn, v: CellValue | undefined): string {
  if (v === undefined || v === null) return '—'
  if (col.type === 'Checkbox') return v ? t('common.yes') : t('common.no')
  if (col.type === 'Select') return optionLabel(col, v)
  return String(v)
}
</script>

<template>
  <section v-if="show" class="meta" :aria-label="t('wiki.pageFields.title')" data-testid="page-custom-fields">
    <header class="head">
      <h2>{{ t('wiki.pageFields.title') }}</h2>
      <Button v-if="canEdit" size="small" :label="t('common.save')" :loading="busy" data-testid="save-custom-fields" @click="save" />
    </header>
  <dl v-if="!canEdit" class="grid">
    <template v-for="col in fields" :key="col.id">
      <dt>{{ col.name }}<span v-if="col.required" class="req"> *</span></dt>
      <dd>{{ displayValue(col, values[col.id]) }}</dd>
    </template>
  </dl>
  <div v-else class="edit-grid">
    <template v-for="col in fields" :key="col.id">
      <label :for="`cf-${col.id}`">{{ col.name }}<span v-if="col.required" class="req"> *</span></label>
      <Checkbox v-if="col.type === 'Checkbox'" :input-id="`cf-${col.id}`" :model-value="!!values[col.id]" binary @update:model-value="(v) => (values[col.id] = v)" />
      <CalendarDateInput v-else-if="col.type === 'Date'" :id="`cf-${col.id}`" :model-value="String(values[col.id] ?? '')" @update:model-value="(v) => (values[col.id] = v)" />
      <select v-else-if="col.type === 'Select'" :id="`cf-${col.id}`" :value="String(values[col.id] ?? '')" @change="(e) => (values[col.id] = (e.target as HTMLSelectElement).value)">
        <option value="">{{ t('wiki.pageFields.empty') }}</option>
        <option v-for="o in col.options" :key="o.id" :value="o.id">{{ o.label }}</option>
      </select>
      <InputText
        v-else
        :id="`cf-${col.id}`"
        :model-value="String(values[col.id] ?? '')"
        :type="col.type === 'Number' ? 'number' : col.type === 'Url' ? 'url' : 'text'"
        dir="auto"
        @update:model-value="(v) => { const s = v ?? ''; if (!s) { delete values[col.id]; return }; values[col.id] = col.type === 'Number' ? Number(s) : s }"
      />
    </template>
  </div>
  </section>
</template>

<style scoped>
.meta { border: 1px solid var(--raavi-border); border-radius: var(--raavi-radius-md); padding: var(--raavi-space-3); display: grid; gap: var(--raavi-space-2); }
.head { display: flex; justify-content: space-between; align-items: center; gap: var(--raavi-space-2); }
h2 { margin: 0; font-size: 1rem; }
.grid { display: grid; grid-template-columns: minmax(6rem, 12rem) 1fr; gap: var(--raavi-space-1) var(--raavi-space-3); margin: 0; }
dt { margin: 0; color: var(--raavi-text-muted); }
dd { margin: 0; }
.edit-grid { display: grid; grid-template-columns: minmax(6rem, 12rem) 1fr; gap: var(--raavi-space-2) var(--raavi-space-3); align-items: center; }
.edit-grid select, .edit-grid input:not([type='checkbox']) { font: inherit; padding: 0.35rem 0.5rem; border: 1px solid var(--raavi-border); border-radius: 4px; background: var(--raavi-surface); color: inherit; }
.req { color: var(--p-red-500, #dc2626); }
</style>