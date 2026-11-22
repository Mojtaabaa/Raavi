<script setup lang="ts">
import { marked } from 'marked'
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
import { aiPromptApi, type AiPrompt, type AiPromptWriteRequest, type AiPromptInputScope, type AiPromptOutputType, type AiPromptAccessLevel, type AiPromptStatsDto } from '@/core/api/ai-prompts'

const { t, te } = useI18n()
const toast = useToast()

const rows = ref<AiPrompt[]>([])
const loading = ref(false)
const q = ref('')
const showEdit = ref(false)
const editing = ref<AiPrompt | 'new' | null>(null)
const saving = ref(false)
const showStats = ref(false)
const statsLoading = ref(false)
const stats = ref<AiPromptStatsDto | null>(null)

// Admin test-run
const testInput = ref('')
const testResult = ref('')
const testStreaming = ref(false)
const testDone = ref(false)
const testError = ref('')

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

function resetTest() {
  testInput.value = ''
  testResult.value = ''
  testDone.value = false
  testError.value = ''
  testStreaming.value = false
}

function openNew() {
  editing.value = 'new'
  form.value = blankForm()
  resetTest()
  showEdit.value = true
}

async function runTest() {
  if (editing.value === 'new' || !editing.value) return
  testResult.value = ''
  testDone.value = false
  testError.value = ''
  testStreaming.value = true
  try {
    for await (const chunk of aiPromptApi.runStream(editing.value.id, { selection: testInput.value || undefined, confirmed: true })) {
      testResult.value += chunk
    }
    testDone.value = true
  } catch (e) {
    testError.value = errorMessage(e, t, te)
  } finally {
    testStreaming.value = false
  }
}

function openEdit(row: AiPrompt) {
  editing.value = row
  resetTest()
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

async function openStats(row: AiPrompt) {
  stats.value = null
  showStats.value = true
  statsLoading.value = true
  try {
    stats.value = await aiPromptApi.adminStats(row.id)
  } catch (e) {
    toast.add({ severity: 'error', summary: errorMessage(e, t, te), life: 5000 })
    showStats.value = false
  } finally {
    statsLoading.value = false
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
          <th>{{ t('aiPrompts.stats.title') }}</th>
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
          <td class="stats-cell">
            <Button icon="pi pi-chart-bar" text size="small" @click="openStats(row)" :title="t('aiPrompts.stats.view')" />
          </td>
          <td class="row-actions">
            <Button icon="pi pi-pencil" text size="small" @click="openEdit(row)" :title="t('common.edit')" />
            <Button icon="pi pi-trash" text size="small" severity="danger" @click="remove(row)" :title="t('common.delete')" />
          </td>
        </tr>
        <tr v-if="rows.length === 0">
          <td colspan="9" class="empty">{{ t('aiPrompts.empty') }}</td>
        </tr>
      </tbody>
    </table>

    <!-- Stats dialog -->
    <Dialog v-model:visible="showStats" modal :header="stats?.promptName ?? t('aiPrompts.stats.title')" :style="{ width: '700px' }">
      <div v-if="statsLoading" class="loading"><i class="pi pi-spin pi-spinner" /> {{ t('common.loading') }}</div>
      <div v-else-if="stats" class="stats-content">
        <div class="stats-summary">
          <div class="stat-card">
            <div class="stat-value">{{ stats.totalRuns }}</div>
            <div class="stat-label">{{ t('aiPrompts.stats.totalRuns') }}</div>
          </div>
          <div class="stat-card">
            <div class="stat-value">{{ stats.totalTokens.toLocaleString() }}</div>
            <div class="stat-label">{{ t('aiPrompts.stats.totalTokens') }}</div>
          </div>
        </div>
        <h4>{{ t('aiPrompts.stats.recentRuns') }}</h4>
        <table v-if="stats.recentRuns.length > 0" class="data-table stats-table">
          <thead>
            <tr>
              <th>{{ t('aiPrompts.stats.scope') }}</th>
              <th>{{ t('aiPrompts.stats.inputLen') }}</th>
              <th>{{ t('aiPrompts.stats.outputLen') }}</th>
              <th>{{ t('aiPrompts.stats.executedAt') }}</th>
            </tr>
          </thead>
          <tbody>
            <tr v-for="(run, i) in stats.recentRuns" :key="i">
              <td>{{ run.inputScope }}</td>
              <td>{{ run.inputLength.toLocaleString() }}</td>
              <td>{{ run.outputLength.toLocaleString() }}</td>
              <td>{{ new Date(run.executedAt).toLocaleString() }}</td>
            </tr>
          </tbody>
        </table>
        <p v-else class="empty">{{ t('aiPrompts.stats.noRuns') }}</p>
      </div>
      <template #footer>
        <Button :label="t('common.close')" @click="showStats = false" />
      </template>
    </Dialog>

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
      <!-- Test run (only for saved prompts) -->
      <div v-if="editing !== 'new'" class="test-run-section">
        <h4 class="test-run-title">{{ t('aiPrompts.testRun.title') }}</h4>
        <div class="field">
          <label>{{ t('aiPrompts.testRun.input') }}</label>
          <Textarea v-model="testInput" class="w-full" rows="3" :placeholder="t('aiPrompts.testRun.inputHint')" />
        </div>
        <Button
          :label="t('aiPrompts.testRun.run')"
          icon="pi pi-bolt"
          size="small"
          :loading="testStreaming"
          :disabled="testStreaming"
          @click="runTest"
        />
        <div v-if="testResult || testStreaming" class="test-result-box">
          <div
            v-if="(form.outputType === 'TextGeneration' || form.outputType === 'ContentGeneration') && testDone"
            class="result-md"
            v-html="marked.parse(testResult, { async: false })"
          />
          <pre v-else class="result-text">{{ testResult }}<span v-if="testStreaming" class="cursor" aria-hidden="true">▌</span></pre>
        </div>
        <p v-if="testError" class="test-error">{{ testError }}</p>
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
.stats-cell { text-align: center; }
.stats-content { display: flex; flex-direction: column; gap: 1rem; }
.stats-summary { display: flex; gap: 1.5rem; }
.stat-card { background: var(--surface-ground); border: 1px solid var(--surface-border); border-radius: 8px; padding: 1rem 1.5rem; text-align: center; min-width: 120px; }
.stat-value { font-size: 1.8rem; font-weight: 700; color: var(--primary-color); }
.stat-label { font-size: 0.8rem; color: var(--raavi-text-muted); margin-top: 0.25rem; }
.stats-table { font-size: 0.85rem; }
.test-run-section { border-top: 1px solid var(--surface-border); margin-top: 1rem; padding-top: 1rem; display: flex; flex-direction: column; gap: 0.75rem; }
.test-run-title { margin: 0; font-size: 0.95rem; color: var(--raavi-text-muted); }
.test-result-box { background: var(--surface-ground); border: 1px solid var(--surface-border); border-radius: 6px; padding: 0.75rem; max-height: 300px; overflow-y: auto; }
.result-text { margin: 0; white-space: pre-wrap; word-break: break-word; font-family: inherit; font-size: 0.85rem; line-height: 1.6; }
.result-md { font-size: 0.85rem; line-height: 1.6; }
.result-md :deep(p) { margin: 0 0 0.4rem; }
.result-md :deep(h1), .result-md :deep(h2), .result-md :deep(h3) { font-size: 0.95rem; font-weight: 600; margin: 0.5rem 0 0.2rem; }
.result-md :deep(ul), .result-md :deep(ol) { margin: 0 0 0.4rem 1.2rem; padding: 0; }
.result-md :deep(code) { background: var(--surface-100); border-radius: 3px; padding: 0.1rem 0.25rem; font-family: monospace; font-size: 0.8em; }
.cursor { animation: blink 1s step-end infinite; color: var(--primary-color); }
@keyframes blink { 50% { opacity: 0; } }
.test-error { color: var(--red-500); margin: 0; font-size: 0.85rem; }
</style>
