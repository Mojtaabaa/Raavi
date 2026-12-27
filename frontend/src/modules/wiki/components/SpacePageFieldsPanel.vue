<script setup lang="ts">
import { onMounted, ref } from 'vue'
import { useI18n } from 'vue-i18n'
import { useToast } from 'primevue/usetoast'
import Button from 'primevue/button'
import Checkbox from 'primevue/checkbox'
import InputText from 'primevue/inputtext'
import Textarea from 'primevue/textarea'
import Message from 'primevue/message'
import Select from 'primevue/select'
import { wikiApi, type SpacePageFieldSchema, type SpaceRequestPlaybook } from '@/core/api/wiki'
import type { ColumnType } from '@/core/api/databases'
import { errorMessage } from '@/core/api/errors'
import { useSpaceContext } from '../spaceContext'

type DraftCol = { id?: string; name: string; type: ColumnType; optionText: string; required: boolean; onRequestForm: boolean }
type PlaybookMode = 'none' | 'library' | 'custom'

const EMPTY_GUID = '00000000-0000-0000-0000-000000000000'

const { t, te } = useI18n()
const toast = useToast()
const ctx = useSpaceContext()

const schema = ref<SpacePageFieldSchema | null>(null)
const etag = ref<string | null>(null)
const draft = ref<DraftCol[]>([])
const requestFormEnabled = ref(false)
const requestFormParentId = ref('')
const requestApproval = ref(false)
const approvalNote = ref('')
const approvalUserIds = ref('')
const playbookMode = ref<PlaybookMode>('none')
const selectedPlaybookId = ref<string | null>(null)
const playbookText = ref('')
const playbooks = ref<SpaceRequestPlaybook[]>([])
const newPlaybookName = ref('')
const newPlaybookSteps = ref('')
const playbookBusy = ref(false)
const busy = ref(false)
const types: ColumnType[] = ['Text', 'Number', 'Date', 'Checkbox', 'Select', 'Url']

const fail = (e: unknown) => toast.add({ severity: 'error', summary: errorMessage(e, t, te), life: 8000 })

function toDraft(fields: SpacePageFieldSchema['fields']): DraftCol[] {
  return fields.map((c) => ({
    id: c.id,
    name: c.name,
    type: c.type,
    optionText: c.options.map((o) => o.label).join('\n'),
    required: !!c.required,
    onRequestForm: !!c.onRequestForm,
  }))
}

function syncPlaybookFromSchema(rf: SpacePageFieldSchema['requestForm']) {
  if (rf.playbookId) {
    playbookMode.value = 'library'
    selectedPlaybookId.value = rf.playbookId
    playbookText.value = ''
  } else if (rf.playbookSteps.length > 0) {
    playbookMode.value = 'custom'
    selectedPlaybookId.value = null
    playbookText.value = rf.playbookSteps.join('\n')
  } else {
    playbookMode.value = 'none'
    selectedPlaybookId.value = null
    playbookText.value = ''
  }
}

function toPayload(cols: DraftCol[]) {
  return cols.map((c) => ({
    id: c.id,
    name: c.name.trim(),
    type: c.type,
    required: c.required,
    onRequestForm: c.onRequestForm,
    options:
      c.type === 'Select'
        ? c.optionText
            .split('\n')
            .map((line) => line.trim())
            .filter(Boolean)
            .map((label) => ({ label }))
        : undefined,
  }))
}

async function loadPlaybooks() {
  if (!ctx.space.value) return
  try {
    playbooks.value = await wikiApi.requestPlaybooks(ctx.space.value.key)
  } catch (e) {
    fail(e)
  }
}

async function load() {
  busy.value = true
  try {
    const r = await wikiApi.spacePageFields(ctx.space.value!.key)
    schema.value = r.value
    etag.value = r.etag
    draft.value = toDraft(r.value.fields)
    requestFormEnabled.value = r.value.requestForm.enabled
    requestFormParentId.value = r.value.requestForm.parentId ?? ''
    requestApproval.value = r.value.requestForm.approval.enabled
    approvalNote.value = r.value.requestForm.approval.note ?? ''
    approvalUserIds.value = r.value.requestForm.approval.userIds.join('\n')
    syncPlaybookFromSchema(r.value.requestForm)
    await loadPlaybooks()
  } catch (e) {
    fail(e)
  } finally {
    busy.value = false
  }
}

function parseGuidLines(text: string): string[] {
  return text
    .split('\n')
    .map((line) => line.trim())
    .filter(Boolean)
}

function parsePlaybook(text: string): string[] {
  return text
    .split('\n')
    .map((line) => line.trim())
    .filter(Boolean)
}

function playbookRequestPayload(): { playbookId: string | null; playbookSteps: string[] } {
  if (playbookMode.value === 'library' && selectedPlaybookId.value) {
    return { playbookId: selectedPlaybookId.value, playbookSteps: [] }
  }
  if (playbookMode.value === 'custom') {
    return { playbookId: EMPTY_GUID, playbookSteps: parsePlaybook(playbookText.value) }
  }
  return { playbookId: EMPTY_GUID, playbookSteps: [] }
}

onMounted(() => void load())

function addField() {
  draft.value.push({ name: '', type: 'Text', optionText: '', required: false, onRequestForm: false })
}

function removeField(i: number) {
  draft.value.splice(i, 1)
}

async function createLibraryPlaybook() {
  const name = newPlaybookName.value.trim()
  const steps = parsePlaybook(newPlaybookSteps.value)
  if (!name || steps.length === 0) return
  playbookBusy.value = true
  try {
    const row = await wikiApi.createRequestPlaybook(ctx.space.value!.key, { name, steps })
    playbooks.value = [...playbooks.value, row].sort((a, b) => a.name.localeCompare(b.name))
    selectedPlaybookId.value = row.id
    playbookMode.value = 'library'
    newPlaybookName.value = ''
    newPlaybookSteps.value = ''
    toast.add({ severity: 'success', summary: t('wiki.pageRequest.playbookSaved'), life: 2500 })
  } catch (e) {
    fail(e)
  } finally {
    playbookBusy.value = false
  }
}

async function deleteLibraryPlaybook(id: string) {
  playbookBusy.value = true
  try {
    await wikiApi.deleteRequestPlaybook(ctx.space.value!.key, id)
    playbooks.value = playbooks.value.filter((p) => p.id !== id)
    if (selectedPlaybookId.value === id) {
      selectedPlaybookId.value = null
      if (playbookMode.value === 'library') playbookMode.value = 'none'
    }
    toast.add({ severity: 'info', summary: t('wiki.pageRequest.playbookDeleted'), life: 2500 })
  } catch (e) {
    fail(e)
  } finally {
    playbookBusy.value = false
  }
}

async function save() {
  busy.value = true
  try {
    const parent = requestFormParentId.value.trim()
    const pb = playbookRequestPayload()
    const r = await wikiApi.updateSpacePageFields(ctx.space.value!.key, etag.value, {
      fields: toPayload(draft.value),
      requestForm: {
        enabled: requestFormEnabled.value,
        parentId: parent ? parent : null,
        requestApproval: requestApproval.value,
        approvalNote: approvalNote.value.trim() || null,
        approvalUserIds: parseGuidLines(approvalUserIds.value),
        playbookId: pb.playbookId,
        playbookSteps: pb.playbookSteps,
      },
    })
    schema.value = r.value
    etag.value = r.etag
    draft.value = toDraft(r.value.fields)
    requestFormEnabled.value = r.value.requestForm.enabled
    requestFormParentId.value = r.value.requestForm.parentId ?? ''
    requestApproval.value = r.value.requestForm.approval.enabled
    approvalNote.value = r.value.requestForm.approval.note ?? ''
    approvalUserIds.value = r.value.requestForm.approval.userIds.join('\n')
    syncPlaybookFromSchema(r.value.requestForm)
    toast.add({ severity: 'success', summary: t('common.saved'), life: 2500 })
  } catch (e) {
    fail(e)
  } finally {
    busy.value = false
  }
}
</script>

<template>
  <div class="panel" data-testid="space-page-fields">
    <p class="muted">{{ t('wiki.pageFields.adminHelp') }}</p>
    <Message v-if="schema && !schema.canManage" severity="warn" :closable="false">{{ t('wiki.space.adminOnly') }}</Message>
    <form v-else class="form" @submit.prevent="save">
      <fieldset v-for="(c, i) in draft" :key="c.id ?? `new-${i}`" class="col" data-testid="page-field-row">
        <InputText v-model="c.name" maxlength="100" :aria-label="t('wiki.pageFields.name')" :placeholder="t('wiki.pageFields.name')" />
        <select v-model="c.type" :disabled="!!c.id" :aria-label="t('databases.columnType')">
          <option v-for="ty in types" :key="ty" :value="ty">{{ t(`databases.types.${ty}`) }}</option>
        </select>
        <Button type="button" text rounded severity="danger" icon="pi pi-trash" :aria-label="t('common.delete')" @click="removeField(i)" />
        <textarea v-if="c.type === 'Select'" v-model="c.optionText" rows="3" :aria-label="t('databases.options')" :placeholder="t('databases.optionsHint')" />
        <label class="req-row">
          <Checkbox v-model="c.required" binary :input-id="`req-${i}`" />
          {{ t('wiki.pageFields.required') }}
        </label>
        <label class="req-row">
          <Checkbox v-model="c.onRequestForm" binary :input-id="`form-${i}`" />
          {{ t('wiki.pageFields.onRequestForm') }}
        </label>
      </fieldset>
      <fieldset class="request-form" data-testid="page-request-form-settings">
        <legend>{{ t('wiki.pageRequest.settingsTitle') }}</legend>
        <label class="req-row">
          <Checkbox v-model="requestFormEnabled" binary input-id="request-form-enabled" />
          {{ t('wiki.pageRequest.settingsEnable') }}
        </label>
        <label class="parent-row">
          <span>{{ t('wiki.pageRequest.settingsParent') }}</span>
          <InputText v-model="requestFormParentId" input-id="request-form-parent" dir="ltr" :placeholder="t('wiki.pageRequest.settingsParentHint')" />
        </label>
        <label class="req-row">
          <Checkbox v-model="requestApproval" binary input-id="request-form-approval" />
          {{ t('wiki.pageRequest.settingsApproval') }}
        </label>
        <label class="parent-row">
          <span>{{ t('wiki.pageRequest.settingsApprovalNote') }}</span>
          <InputText v-model="approvalNote" input-id="request-form-approval-note" dir="auto" />
        </label>
        <label class="parent-row">
          <span>{{ t('wiki.pageRequest.settingsApprovers') }}</span>
          <Textarea v-model="approvalUserIds" input-id="request-form-approvers" rows="2" dir="ltr" :placeholder="t('wiki.pageRequest.settingsApproversHint')" />
        </label>
        <div class="playbook-block">
          <label class="parent-row">
            <span>{{ t('wiki.pageRequest.settingsPlaybook') }}</span>
            <Select
              v-model="playbookMode"
              :options="[
                { value: 'none', label: t('wiki.pageRequest.playbookModeNone') },
                { value: 'library', label: t('wiki.pageRequest.playbookModeLibrary') },
                { value: 'custom', label: t('wiki.pageRequest.playbookModeCustom') },
              ]"
              option-label="label"
              option-value="value"
              input-id="request-form-playbook-mode"
            />
          </label>
          <label v-if="playbookMode === 'library'" class="parent-row">
            <span>{{ t('wiki.pageRequest.playbookLibraryPick') }}</span>
            <Select
              v-model="selectedPlaybookId"
              :options="playbooks"
              option-label="name"
              option-value="id"
              :placeholder="t('wiki.pageRequest.playbookLibraryPick')"
              show-clear
              input-id="request-form-playbook-library"
            />
          </label>
          <label v-if="playbookMode === 'custom'" class="parent-row">
            <span>{{ t('wiki.pageRequest.settingsPlaybookHint') }}</span>
            <Textarea v-model="playbookText" input-id="request-form-playbook" rows="4" dir="auto" :placeholder="t('wiki.pageRequest.settingsPlaybookHint')" />
          </label>
          <div class="library-admin">
            <p class="library-title">{{ t('wiki.pageRequest.playbookLibraryTitle') }}</p>
            <p class="muted small">{{ t('wiki.pageRequest.playbookLibraryHint') }}</p>
            <ul v-if="playbooks.length" class="playbook-list">
              <li v-for="p in playbooks" :key="p.id">
                <span>{{ p.name }}</span>
                <span class="muted small">({{ p.steps.length }})</span>
                <Button type="button" size="small" text severity="danger" icon="pi pi-trash" :aria-label="t('common.delete')" :loading="playbookBusy" @click="deleteLibraryPlaybook(p.id)" />
              </li>
            </ul>
            <p v-else class="muted small">{{ t('wiki.pageRequest.playbookLibraryEmpty') }}</p>
            <div class="library-add">
              <InputText v-model="newPlaybookName" maxlength="120" :placeholder="t('wiki.pageRequest.playbookName')" />
              <Textarea v-model="newPlaybookSteps" rows="3" dir="auto" :placeholder="t('wiki.pageRequest.settingsPlaybookHint')" />
              <Button type="button" size="small" :label="t('wiki.pageRequest.playbookAdd')" :loading="playbookBusy" :disabled="!newPlaybookName.trim() || !newPlaybookSteps.trim()" @click="createLibraryPlaybook" />
            </div>
          </div>
        </div>
      </fieldset>
      <Button type="button" severity="secondary" outlined icon="pi pi-plus" :label="t('wiki.pageFields.add')" data-testid="add-page-field" @click="addField" />
      <Button type="submit" :label="t('common.save')" :loading="busy" :disabled="draft.some((c) => !c.name.trim())" data-testid="save-page-fields" />
    </form>
  </div>
</template>

<style scoped>
.panel { display: grid; gap: var(--raavi-space-3); }
.form { display: grid; gap: var(--raavi-space-2); }
.col { display: grid; grid-template-columns: 1fr 9rem auto; gap: var(--raavi-space-2); border: 1px solid var(--raavi-border); border-radius: var(--raavi-radius-sm); padding: var(--raavi-space-2); align-items: start; }
.col textarea { grid-column: 1 / -1; font: inherit; }
.muted { color: var(--raavi-text-muted); margin: 0; }
.small { font-size: 0.8125rem; }
.req-row { grid-column: 1 / -1; display: inline-flex; gap: var(--raavi-space-2); align-items: center; font-size: 0.9rem; }
.request-form { border: 1px solid var(--raavi-border); border-radius: var(--raavi-radius-sm); padding: var(--raavi-space-2); display: grid; gap: var(--raavi-space-2); }
.parent-row { display: grid; gap: 0.35rem; font-size: 0.9rem; }
.playbook-block { display: grid; gap: var(--raavi-space-2); }
.library-admin { border-block-start: 1px solid var(--raavi-border); padding-block-start: var(--raavi-space-2); display: grid; gap: var(--raavi-space-2); }
.library-title { margin: 0; font-size: 0.9rem; font-weight: 600; }
.playbook-list { margin: 0; padding-inline-start: 1.25rem; display: grid; gap: 0.35rem; }
.playbook-list li { display: flex; flex-wrap: wrap; align-items: center; gap: var(--raavi-space-2); }
.library-add { display: grid; gap: var(--raavi-space-2); }
</style>