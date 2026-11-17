<script setup lang="ts">
import { onMounted, ref } from 'vue'
import { useI18n } from 'vue-i18n'
import { useToast } from 'primevue/usetoast'
import Button from 'primevue/button'
import Dialog from 'primevue/dialog'
import InputText from 'primevue/inputtext'
import Textarea from 'primevue/textarea'
import Select from 'primevue/select'
import InputNumber from 'primevue/inputnumber'
import ToggleSwitch from 'primevue/toggleswitch'
import { errorMessage } from '@/core/api/errors'
import { aiPromptApi, type AiPrompt, type AiPromptWriteRequest, type AiPromptInputScope, type AiPromptOutputType, type AiPromptAccessLevel } from '@/core/api/ai-prompts'

const { t, te } = useI18n()
const toast = useToast()

const rows = ref<AiPrompt[]>([])
const loading = ref(false)
const q = ref('')
const showEdit = ref(false)
const editing = ref<AiPrompt | 'new' | null>(null)
const saving = ref(false)

const blankForm = (): AiPromptWriteRequest => ({
  name: '',
  description: null,
  icon: null,
  category: null,
  systemPrompt: null,
  userPromptTemplate: '',
  inputScope: 'Both',
  outputType: 'TextGeneration',
  aiModel: null,
  temperature: null,
  maxOutputTokens: null,
  accessLevel: 'Editors',
  allowOnSelection: true,
  allowOnPage: true,
  requiresApplyConfirmation: true,
  sortOrder: 0,
})

const form = ref<AiPromptWriteRequest>(blankForm())

const inputScopeOptions = [
  { label: t('aiPrompts.scope.Selection'), value: 'Selection' },
  { label: t('aiPrompts.scope.Page'), value: 'Page' },
  { label: t('aiPrompts.scope.Both'), value: 'Both' },
]

const outputTypeOptions = [
  { label: t('aiPrompts.output.Analysis'), value: 'Analysis' },
  { label: t('aiPrompts.output.TextGeneration'), value: 'TextGeneration' },
  { label: t('aiPrompts.output.ContentGeneration'), value: 'ContentGeneration' },
]

const accessLevelOptions = [
  { label: t('aiPrompts.access.All'), value: 'All' },
  { label: t('aiPrompts.access.Editors'), value: 'Editors' },
  { label: t('aiPrompts.access.Admins'), value: 'Admins' },
]

async function load() {
  loading.value = true
  try {
    rows.value = await aiPromptApi.adminList({ q: q.value || undefined, take: 200 })
  } catch (e) {
    toast.add({ severity: 'error', summary: errorMessage(e, t, te), life: 5000 })
  } finally {
    loading.value = false
  }
}

function openNew() {
  editing.value = 'new'
  form.value = blankForm()
  showEdit.value = true
}

function openEdit(row: AiPrompt) {
  editing.value = row
  form.value = {
    name: row.name,
    description: row.description,
    icon: row.icon,
    category: row.category,
    systemPrompt: row.systemPrompt,
    userPromptTemplate: row.userPromptTemplate,
    inputScope: row.inputScope,
    outputType: row.outputType,
    aiModel: row.aiModel,
    temperature: row.temperature,
    maxOutputTokens: row.maxOutputTokens,
    accessLevel: row.accessLevel,
    allowOnSelection: row.allowOnSelection,
    allowOnPage: row.allowOnPage,
    requiresApplyConfirmation: row.requiresApplyConfirmation,
    sortOrder: row.sortOrder,
  }
  showEdit.value = true
}

async function save() {
  saving.value = true
  try {
    if (editing.value === 'new') {
      await aiPromptApi.adminCreate(form.value)
    } else if (editing.value) {
      await aiPromptApi.adminUpdate(editing.value.id, editing.value.revision, form.value)
    }
    showEdit.value = false
    toast.add({ severity: 'success', summary: t('common.saved'), life: 2500 })
    await load()
  } catch (e) {
    toast.add({ severity: 'error', summary: errorMessage(e, t, te), life: 5000 })
  } finally {
    saving.value = false
  }
}

async function toggleEnabled(row: AiPrompt) {
  try {
    if (row.isEnabled) await aiPromptApi.adminDisable(row.id)
    else await aiPromptApi.adminEnable(row.id)
    await load()
  } catch (e) {
    toast.add({ severity: 'error', summary: errorMessage(e, t, te), life: 5000 })
  }
}

async function remove(row: AiPrompt) {
  if (!confirm(t('aiPrompts.deleteConfirm', { name: row.name }))) return
  try {
    await aiPromptApi.adminDelete(row.id)
    await load()
    toast.add({ severity: 'success', summary: t('common.deleted'), life: 2500 })
  } catch (e) {
    toast.add({ severity: 'error', summary: errorMessage(e, t, te), life: 5000 })
  }
}

onMounted(load)
</script>

<template>
  <div class="ai-prompts-admin">
    <div class="page-header">
      <h1>{{ t('nav.aiPrompts') }}</h1>
      <div class="header-actions">
        <InputText v-model="q" :placeholder="t('common.search')" @keyup.enter="load" class="search-input" />
        <Button :label="t('common.search')" icon="pi pi-search" @click="load" outlined />
        <Button :label="t('aiPrompts.newPrompt')" icon="pi pi-plus" @click="openNew" />
      </div>
    </div>

    <div v-if="loading" class="loading">
      <i class="pi pi-spin pi-spinner" /> {{ t('common.loading') }}
    </div>

    <table v-else class="data-table">
      <thead>
        <tr>
          <th>{{ t('aiPrompts.fields.name') }}</th>
          <th>{{ t('aiPrompts.fields.category') }}</th>
          <th>{{ t('aiPrompts.fields.inputScope') }}</th>
          <th>{{ t('aiPrompts.fields.outputType') }}</th>
          <th>{{ t('aiPrompts.fields.accessLevel') }}</th>
          <th>{{ t('aiPrompts.fields.sortOrder') }}</th>
          <th>{{ t('aiPrompts.fields.enabled') }}</th>
          <th></th>
        </tr>
      </thead>
      <tbody>
        <tr v-for="row in rows" :key="row.id" :class="{ disabled: !row.isEnabled }">
          <td>
            <i v-if="row.icon" :class="['pi', row.icon, 'row-icon']" />
            {{ row.name }}
          </td>
          <td>{{ row.category ?? '—' }}</td>
          <td>{{ t(`aiPrompts.scope.${row.inputScope}`) }}</td>
          <td>{{ t(`aiPrompts.output.${row.outputType}`) }}</td>
          <td>{{ t(`aiPrompts.access.${row.accessLevel}`) }}</td>
          <td>{{ row.sortOrder }}</td>
          <td>
            <ToggleSwitch :modelValue="row.isEnabled" @update:modelValue="toggleEnabled(row)" />
          </td>
          <td class="row-actions">
            <Button icon="pi pi-pencil" text size="small" @click="openEdit(row)" :title="t('common.edit')" />
            <Button icon="pi pi-trash" text size="small" severity="danger" @click="remove(row)" :title="t('common.delete')" />
          </td>
        </tr>
        <tr v-if="rows.length === 0">
          <td colspan="8" class="empty">{{ t('aiPrompts.empty') }}</td>
        </tr>
      </tbody>
    </table>

    <!-- Edit dialog -->
    <Dialog v-model:visible="showEdit" modal :header="editing === 'new' ? t('aiPrompts.newPrompt') : t('aiPrompts.editPrompt')" :style="{ width: '700px' }">
      <div class="edit-form">
        <div class="field">
          <label>{{ t('aiPrompts.fields.name') }} *</label>
          <InputText v-model="form.name" class="w-full" />
        </div>
        <div class="field-row">
          <div class="field">
            <label>{{ t('aiPrompts.fields.icon') }}</label>
            <InputText v-model="(form as any).icon" class="w-full" :placeholder="'pi-bolt'" />
          </div>
          <div class="field">
            <label>{{ t('aiPrompts.fields.category') }}</label>
            <InputText v-model="(form as any).category" class="w-full" />
          </div>
        </div>
        <div class="field">
          <label>{{ t('aiPrompts.fields.description') }}</label>
          <InputText v-model="(form as any).description" class="w-full" />
        </div>
        <div class="field">
          <label>{{ t('aiPrompts.fields.systemPrompt') }}</label>
          <Textarea v-model="(form as any).systemPrompt" class="w-full" rows="3" :placeholder="t('aiPrompts.systemPromptHint')" />
        </div>
        <div class="field">
          <label>{{ t('aiPrompts.fields.userPromptTemplate') }} *</label>
          <Textarea v-model="form.userPromptTemplate" class="w-full" rows="4" :placeholder="t('aiPrompts.userPromptHint')" />
        </div>
        <div class="field-row">
          <div class="field">
            <label>{{ t('aiPrompts.fields.inputScope') }}</label>
            <Select v-model="form.inputScope" :options="inputScopeOptions" optionLabel="label" optionValue="value" class="w-full" />
          </div>
          <div class="field">
            <label>{{ t('aiPrompts.fields.outputType') }}</label>
            <Select v-model="form.outputType" :options="outputTypeOptions" optionLabel="label" optionValue="value" class="w-full" />
          </div>
          <div class="field">
            <label>{{ t('aiPrompts.fields.accessLevel') }}</label>
            <Select v-model="form.accessLevel" :options="accessLevelOptions" optionLabel="label" optionValue="value" class="w-full" />
          </div>
        </div>
        <div class="field-row">
          <div class="field">
            <label>{{ t('aiPrompts.fields.aiModel') }}</label>
            <InputText v-model="(form as any).aiModel" class="w-full" :placeholder="t('aiPrompts.aiModelHint')" />
          </div>
          <div class="field">
            <label>{{ t('aiPrompts.fields.temperature') }}</label>
            <InputNumber v-model="(form as any).temperature" :min="0" :max="2" :step="0.1" :minFractionDigits="1" class="w-full" />
          </div>
          <div class="field">
            <label>{{ t('aiPrompts.fields.maxOutputTokens') }}</label>
            <InputNumber v-model="(form as any).maxOutputTokens" :min="1" :max="32000" class="w-full" />
          </div>
        </div>
        <div class="field-row">
          <div class="field">
            <label>{{ t('aiPrompts.fields.sortOrder') }}</label>
            <InputNumber v-model="form.sortOrder" :min="0" class="w-full" />
          </div>
        </div>
        <div class="field-row flags">
          <label class="flag-item">
            <ToggleSwitch v-model="form.allowOnSelection" />
            {{ t('aiPrompts.fields.allowOnSelection') }}
          </label>
          <label class="flag-item">
            <ToggleSwitch v-model="form.allowOnPage" />
            {{ t('aiPrompts.fields.allowOnPage') }}
          </label>
          <label class="flag-item">
            <ToggleSwitch v-model="form.requiresApplyConfirmation" />
            {{ t('aiPrompts.fields.requiresApplyConfirmation') }}
          </label>
        </div>
      </div>
      <template #footer>
        <Button :label="t('common.cancel')" text @click="showEdit = false" />
        <Button :label="t('common.save')" icon="pi pi-check" :loading="saving" @click="save" />
      </template>
    </Dialog>
  </div>
</template>

<style scoped>
.ai-prompts-admin { padding: 1.5rem; max-width: 1200px; margin: 0 auto; }
.page-header { display: flex; align-items: center; gap: 1rem; margin-bottom: 1.5rem; flex-wrap: wrap; }
.page-header h1 { margin: 0; font-size: 1.5rem; flex: 1; }
.header-actions { display: flex; gap: 0.5rem; align-items: center; }
.search-input { width: 220px; }
.loading { padding: 2rem; text-align: center; color: var(--raavi-text-muted); }
.data-table { width: 100%; border-collapse: collapse; }
.data-table th { text-align: start; padding: 0.5rem 0.75rem; border-bottom: 2px solid var(--surface-border); font-size: 0.8rem; text-transform: uppercase; color: var(--raavi-text-muted); }
.data-table td { padding: 0.6rem 0.75rem; border-bottom: 1px solid var(--surface-border); }
.data-table tr.disabled td { opacity: 0.55; }
.row-icon { margin-inline-end: 0.4rem; }
.row-actions { white-space: nowrap; text-align: end; }
.empty { text-align: center; color: var(--raavi-text-muted); padding: 2rem; }
.edit-form { display: flex; flex-direction: column; gap: 1rem; }
.field { display: flex; flex-direction: column; gap: 0.3rem; }
.field label { font-size: 0.85rem; font-weight: 500; }
.field-row { display: grid; grid-template-columns: repeat(auto-fill, minmax(180px, 1fr)); gap: 1rem; }
.flags { align-items: center; flex-wrap: wrap; }
.flag-item { display: flex; align-items: center; gap: 0.5rem; font-size: 0.9rem; cursor: pointer; }
.w-full { width: 100%; }
</style>
