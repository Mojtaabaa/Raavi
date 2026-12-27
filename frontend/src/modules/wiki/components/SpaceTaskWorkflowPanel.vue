<script setup lang="ts">
import { computed, onMounted, ref } from 'vue'
import { useI18n } from 'vue-i18n'
import { useToast } from 'primevue/usetoast'
import { useConfirm } from 'primevue/useconfirm'
import Button from 'primevue/button'
import DataTable from 'primevue/datatable'
import Column from 'primevue/column'
import InputText from 'primevue/inputtext'
import Select from 'primevue/select'
import Checkbox from 'primevue/checkbox'
import ToggleSwitch from 'primevue/toggleswitch'
import Message from 'primevue/message'
import {
  tasksApi,
  type TaskWorkflowDefinition,
  type TaskWorkflowDraftDocument,
  type TaskWorkflowDraftTransition,
  type TaskWorkflowVersionSummary,
} from '@/core/api/tasks'
import { ApiError } from '@/core/api/http'
import { errorMessage } from '@/core/api/errors'
import ErrorHelp from '@/app/ErrorHelp.vue'
import { useFeatureStore } from '@/stores/features'
import { useSpaceContext } from '../spaceContext'

const { t, te } = useI18n()
const toast = useToast()
const confirm = useConfirm()
const ctx = useSpaceContext()
const features = useFeatureStore()

const def = ref<TaskWorkflowDefinition | null>(null)
const loadError = ref<unknown>(null)
const draft = ref<TaskWorkflowDraftDocument | null>(null)
const versions = ref<TaskWorkflowVersionSummary[]>([])
const busy = ref(false)

const categoryOptions = computed(() =>
  (['Active', 'Terminal', 'Cancelled'] as const).map((value) => ({ value, label: t(`tasks.workflow.categories.${value}`) })),
)
const permissionOptions = computed(() =>
  (['Edit', 'Complete', 'Administer'] as const).map((value) => ({ value, label: t(`tasks.workflow.permissions.${value}`) })),
)
const statusKeyOptions = computed(() =>
  (draft.value?.statuses ?? []).map((s) => ({ value: s.key, label: `${s.name} (${s.key})` })),
)
const canAddTransition = computed(() => (draft.value?.statuses.length ?? 0) >= 2)

const fail = (e: unknown) => toast.add({ severity: 'error', summary: errorMessage(e, t, te), life: 8000 })
const ok = () => toast.add({ severity: 'success', summary: t('common.saved'), life: 2500 })

async function load() {
  if (!features.on('Tasks')) {
    loadError.value = new ApiError(403, 'feature.disabled', 'Tasks feature is disabled.')
    return
  }
  busy.value = true
  loadError.value = null
  try {
    def.value = await tasksApi.spaceWorkflow(ctx.space.value!.key)
    draft.value = structuredClone(def.value.draft ?? { statuses: [], transitions: [] })
    versions.value = await tasksApi.listWorkflowVersions(def.value.id)
  } catch (e) {
    loadError.value = e
    fail(e)
  } finally {
    busy.value = false
  }
}

onMounted(() => void load())

async function saveDraft() {
  if (!def.value || !draft.value) return
  busy.value = true
  try {
    def.value = await tasksApi.saveWorkflowDraft(def.value, draft.value)
    draft.value = structuredClone(def.value.draft ?? draft.value)
    ok()
  } catch (e) {
    fail(e)
  } finally {
    busy.value = false
  }
}

async function publish() {
  if (!def.value) return
  await saveDraft()
  if (!def.value) return
  busy.value = true
  try {
    await tasksApi.publishWorkflow(def.value)
    await load()
    toast.add({ severity: 'success', summary: t('tasks.workflow.published'), life: 4000 })
  } catch (e) {
    fail(e)
  } finally {
    busy.value = false
  }
}

async function onEnabledChange() {
  if (!def.value) return
  busy.value = true
  try {
    const enabled = def.value.isEnabled
    def.value = enabled ? await tasksApi.enableWorkflow(def.value) : await tasksApi.disableWorkflow(def.value)
    ok()
  } catch (e) {
    fail(e)
    await load()
  } finally {
    busy.value = false
  }
}

function migrateTasks() {
  if (!def.value) return
  confirm.require({
    message: t('tasks.workflow.migrateConfirm'),
    header: t('tasks.workflow.migrate'),
    accept: async () => {
      busy.value = true
      try {
        const r = await tasksApi.migrateTasksToLatest(ctx.space.value!.key)
        toast.add({ severity: 'success', summary: t('tasks.workflow.migrated', { n: r.migratedCount, v: r.targetVersion }), life: 5000 })
      } catch (e) {
        fail(e)
      } finally {
        busy.value = false
      }
    },
  })
}

function setInitial(key: string) {
  if (!draft.value) return
  for (const s of draft.value.statuses) {
    s.isInitial = s.key === key
  }
}

function addTransition() {
  if (!draft.value) return
  if (!canAddTransition.value) {
    toast.add({ severity: 'warn', summary: t('tasks.workflow.needTwoStatuses'), life: 5000 })
    return
  }
  const fromKey = statusKeyOptions.value.find((o) => o.value === 'open')?.value ?? statusKeyOptions.value[0]!.value
  const toKey = statusKeyOptions.value.find((o) => o.value === 'done')?.value ?? statusKeyOptions.value[1]!.value
  const row: TaskWorkflowDraftTransition = {
    fromKey,
    toKey,
    key: null,
    name: t('tasks.workflow.newTransition'),
    requiredPermission: 'Edit',
    sortOrder: draft.value.transitions.length,
  }
  draft.value.transitions = [...draft.value.transitions, row]
  toast.add({ severity: 'info', summary: t('tasks.workflow.saveDraftFirst'), life: 4500 })
}

function removeTransitionByRow(row: TaskWorkflowDraftTransition) {
  if (!draft.value) return
  draft.value.transitions = draft.value.transitions.filter((x) => x !== row)
}

function addInProgressStep() {
  if (!draft.value || draft.value.statuses.some((s) => s.key === 'in_progress')) return
  if (!draft.value.statuses.some((s) => s.key === 'open') || !draft.value.statuses.some((s) => s.key === 'done')) return
  draft.value = {
    statuses: [
      ...draft.value.statuses,
      { key: 'in_progress', name: 'In progress', category: 'Active', color: '#2563EB', sortOrder: 1, isInitial: false, requiresCompleteGuards: false },
    ].map((s, i) => ({ ...s, sortOrder: i })),
    transitions: [
      ...draft.value.transitions.filter((t) => !(t.fromKey === 'open' && t.toKey === 'done')),
      { fromKey: 'open', toKey: 'in_progress', key: 'start', name: 'Start', requiredPermission: 'Edit', sortOrder: 0 },
      { fromKey: 'in_progress', toKey: 'done', key: 'complete', name: 'Complete', requiredPermission: 'Complete', sortOrder: 1 },
      ...draft.value.transitions.filter((t) => t.key === 'reopen'),
    ],
  }
}
</script>

<template>
  <Message v-if="loadError" severity="error" :closable="false">{{ errorMessage(loadError, t, te) }}</Message>
  <ErrorHelp v-if="loadError" :error="loadError" data-testid="task-workflow-error-help" />
  <Message severity="info" :closable="false">{{ t('tasks.workflow.help') }}</Message>
  <p v-if="def" class="muted">{{ t('tasks.workflow.version', { n: def.latestPublishedVersion }) }}</p>
  <div v-if="def" class="enabled">
    <label for="wf-enabled">{{ t('tasks.workflow.enabled') }}</label>
    <ToggleSwitch v-model="def.isEnabled" input-id="wf-enabled" :disabled="busy" @update:model-value="onEnabledChange" />
  </div>

  <h3>{{ t('tasks.workflow.statuses') }}</h3>
  <DataTable v-if="draft" :value="draft.statuses" data-key="key" size="small">
    <Column field="key" :header="t('tasks.workflow.key')" />
    <Column :header="t('tasks.workflow.name')">
      <template #body="{ data }">
        <InputText v-model="data.name" class="w-full" maxlength="120" />
      </template>
    </Column>
    <Column :header="t('tasks.workflow.category')">
      <template #body="{ data }">
        <Select v-model="data.category" :options="categoryOptions" option-label="label" option-value="value" />
      </template>
    </Column>
    <Column :header="t('tasks.workflow.color')">
      <template #body="{ data }">
        <InputText v-model="data.color" maxlength="32" dir="ltr" />
      </template>
    </Column>
    <Column :header="t('tasks.workflow.initial')">
      <template #body="{ data }">
        <Checkbox :model-value="data.isInitial" binary :input-id="`init-${data.key}`" @update:model-value="setInitial(data.key)" />
      </template>
    </Column>
    <Column :header="t('tasks.workflow.guards')">
      <template #body="{ data }">
        <Checkbox v-model="data.requiresCompleteGuards" binary :disabled="data.category !== 'Terminal' && data.category !== 'Cancelled'" />
      </template>
    </Column>
  </DataTable>

  <h3>{{ t('tasks.workflow.transitions') }}</h3>
  <DataTable v-if="draft" :value="draft.transitions" size="small">
    <Column :header="t('tasks.workflow.from')">
      <template #body="{ data }">
        <Select v-model="data.fromKey" :options="statusKeyOptions" option-label="label" option-value="value" />
      </template>
    </Column>
    <Column :header="t('tasks.workflow.to')">
      <template #body="{ data }">
        <Select v-model="data.toKey" :options="statusKeyOptions" option-label="label" option-value="value" />
      </template>
    </Column>
    <Column :header="t('tasks.workflow.transitionKey')">
      <template #body="{ data }">
        <InputText v-model="data.key" maxlength="64" dir="ltr" />
      </template>
    </Column>
    <Column :header="t('tasks.workflow.name')">
      <template #body="{ data }">
        <InputText v-model="data.name" maxlength="120" />
      </template>
    </Column>
    <Column :header="t('tasks.workflow.permission')">
      <template #body="{ data }">
        <Select v-model="data.requiredPermission" :options="permissionOptions" option-label="label" option-value="value" />
      </template>
    </Column>
    <Column>
      <template #body="{ data }">
        <Button text severity="danger" icon="pi pi-trash" :aria-label="t('common.delete')" @click="removeTransitionByRow(data)" />
      </template>
    </Column>
  </DataTable>
  <p v-if="draft && !canAddTransition" class="muted small">{{ t('tasks.workflow.needTwoStatuses') }}</p>
  <Button type="button" size="small" text icon="pi pi-plus" :label="t('tasks.workflow.addTransition')" :disabled="!draft || busy" @click="addTransition" />

  <h3>{{ t('tasks.workflow.versions') }}</h3>
  <DataTable :value="versions" size="small">
    <Column field="version" :header="t('tasks.workflow.versionCol')" />
    <Column :header="t('tasks.workflow.publishedAt')">
      <template #body="{ data }">{{ new Date(data.publishedAt).toLocaleString() }}</template>
    </Column>
  </DataTable>

  <div class="row">
    <Button type="button" size="small" outlined :label="t('tasks.workflow.addInProgress')" :disabled="busy || !draft" @click="addInProgressStep" />
    <Button type="button" size="small" outlined :label="t('tasks.workflow.migrate')" :disabled="busy || !def" @click="migrateTasks" />
    <Button type="button" size="small" :label="t('common.save')" :loading="busy" :disabled="!def" @click="saveDraft" />
    <Button type="button" size="small" severity="success" :label="t('tasks.workflow.publish')" :loading="busy" :disabled="!def || def.isEnabled === false" @click="publish" />
  </div>
</template>

<style scoped>
.row {
  display: flex;
  flex-wrap: wrap;
  gap: 0.5rem;
  margin-block-start: 1rem;
}
.muted {
  color: var(--p-text-muted-color);
}
.small {
  font-size: 0.85rem;
}
.enabled {
  display: flex;
  align-items: center;
  gap: 0.75rem;
  margin-block: 0.75rem 1rem;
}
h3 {
  margin-block: 1.25rem 0.5rem;
  font-size: 1rem;
}
</style>