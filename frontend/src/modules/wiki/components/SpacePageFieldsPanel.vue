<script setup lang="ts">
import { onMounted, ref } from 'vue'
import { useI18n } from 'vue-i18n'
import { useToast } from 'primevue/usetoast'
import Button from 'primevue/button'
import Checkbox from 'primevue/checkbox'
import InputText from 'primevue/inputtext'
import Message from 'primevue/message'
import { wikiApi, type SpacePageFieldSchema } from '@/core/api/wiki'
import type { ColumnType } from '@/core/api/databases'
import { errorMessage } from '@/core/api/errors'
import { useSpaceContext } from '../spaceContext'

type DraftCol = { id?: string; name: string; type: ColumnType; optionText: string; required: boolean; onRequestForm: boolean }

const { t, te } = useI18n()
const toast = useToast()
const ctx = useSpaceContext()

const schema = ref<SpacePageFieldSchema | null>(null)
const etag = ref<string | null>(null)
const draft = ref<DraftCol[]>([])
const requestFormEnabled = ref(false)
const requestFormParentId = ref('')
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

async function load() {
  busy.value = true
  try {
    const r = await wikiApi.spacePageFields(ctx.space.value!.key)
    schema.value = r.value
    etag.value = r.etag
    draft.value = toDraft(r.value.fields)
    requestFormEnabled.value = r.value.requestForm.enabled
    requestFormParentId.value = r.value.requestForm.parentId ?? ''
  } catch (e) {
    fail(e)
  } finally {
    busy.value = false
  }
}

onMounted(() => void load())

function addField() {
  draft.value.push({ name: '', type: 'Text', optionText: '', required: false, onRequestForm: false })
}

function removeField(i: number) {
  draft.value.splice(i, 1)
}

async function save() {
  busy.value = true
  try {
    const parent = requestFormParentId.value.trim()
    const r = await wikiApi.updateSpacePageFields(ctx.space.value!.key, etag.value, {
      fields: toPayload(draft.value),
      requestForm: {
        enabled: requestFormEnabled.value,
        parentId: parent ? parent : null,
      },
    })
    schema.value = r.value
    etag.value = r.etag
    draft.value = toDraft(r.value.fields)
    requestFormEnabled.value = r.value.requestForm.enabled
    requestFormParentId.value = r.value.requestForm.parentId ?? ''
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
.req-row { grid-column: 1 / -1; display: inline-flex; gap: var(--raavi-space-2); align-items: center; font-size: 0.9rem; }
.request-form { border: 1px solid var(--raavi-border); border-radius: var(--raavi-radius-sm); padding: var(--raavi-space-2); display: grid; gap: var(--raavi-space-2); }
.parent-row { display: grid; gap: 0.35rem; font-size: 0.9rem; }
</style>