<script setup lang="ts">
import { useI18n } from 'vue-i18n'
import InputText from 'primevue/inputtext'
import Checkbox from 'primevue/checkbox'
import CalendarDateInput from '@/app/CalendarDateInput.vue'
import type { CellValue } from '@/core/api/databases'
import type { PageFieldColumn } from '@/core/api/wiki'

defineProps<{ fields: PageFieldColumn[] }>()

const values = defineModel<Record<string, CellValue>>('values', { required: true })

const { t } = useI18n()

function setValue(col: PageFieldColumn, v: CellValue | undefined) {
  if (v === undefined || v === null || v === '') {
    const next = { ...values.value }
    delete next[col.id]
    values.value = next
    return
  }
  values.value = { ...values.value, [col.id]: v }
}
</script>

<template>
  <div class="edit-grid" data-testid="custom-field-inputs">
    <template v-for="col in fields" :key="col.id">
      <label :for="`cf-${col.id}`">{{ col.name }}<span v-if="col.required" class="req"> *</span></label>
      <Checkbox
        v-if="col.type === 'Checkbox'"
        :input-id="`cf-${col.id}`"
        :model-value="!!values[col.id]"
        binary
        @update:model-value="(v) => setValue(col, v)"
      />
      <CalendarDateInput
        v-else-if="col.type === 'Date'"
        :id="`cf-${col.id}`"
        :model-value="String(values[col.id] ?? '')"
        @update:model-value="(v) => setValue(col, v)"
      />
      <select
        v-else-if="col.type === 'Select'"
        :id="`cf-${col.id}`"
        :value="String(values[col.id] ?? '')"
        @change="(e) => setValue(col, (e.target as HTMLSelectElement).value)"
      >
        <option value="">{{ t('wiki.pageFields.empty') }}</option>
        <option v-for="o in col.options" :key="o.id" :value="o.id">{{ o.label }}</option>
      </select>
      <InputText
        v-else
        :id="`cf-${col.id}`"
        :model-value="String(values[col.id] ?? '')"
        :type="col.type === 'Number' ? 'number' : col.type === 'Url' ? 'url' : 'text'"
        dir="auto"
        @update:model-value="(v) => {
          const s = v ?? ''
          if (!s) setValue(col, undefined)
          else setValue(col, col.type === 'Number' ? Number(s) : s)
        }"
      />
    </template>
  </div>
</template>

<style scoped>
.edit-grid {
  display: grid;
  grid-template-columns: minmax(6rem, 12rem) 1fr;
  gap: var(--raavi-space-2) var(--raavi-space-3);
  align-items: center;
}
.edit-grid select,
.edit-grid input:not([type='checkbox']) {
  font: inherit;
  padding: 0.35rem 0.5rem;
  border: 1px solid var(--raavi-border);
  border-radius: 4px;
  background: var(--raavi-surface);
  color: inherit;
}
.req {
  color: var(--p-red-500, #dc2626);
}
</style>