<script setup lang="ts">
import { computed, onMounted, ref, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import { useRoute } from 'vue-router'
import { useConfirm } from 'primevue/useconfirm'
import { useToast } from 'primevue/usetoast'
import Button from 'primevue/button'
import Dialog from 'primevue/dialog'
import InputText from 'primevue/inputtext'
import WorkflowFlow from './WorkflowFlow.vue'
import PrincipalPicker from '@/modules/wiki/components/PrincipalPicker.vue'
import {
  OPERATORS,
  conditionValueValid,
  fieldsForTrigger,
  formatPageCustomFieldCondition,
  isTaskTrigger,
  parsePageCustomFieldCondition,
  recipientsForTrigger,
  workflowsApi,
  type WfAction,
  type WfCondition,
  type WfField,
  type Workflow,
  type WorkflowRun,
} from '@/core/api/workflows'
import { webhooksApi, type Webhook } from '@/core/api/integrations'
import { wikiApi, type PageFieldColumn, type Space } from '@/core/api/wiki'
import { errorMessage } from '@/core/api/errors'
import ErrorHelp from '@/app/ErrorHelp.vue'
import { describeWorkflowRunMessage } from './workflowRunMessage'
import { formatDate } from '@/core/i18n/locales'
import { useLocaleStore } from '@/stores/locale'

/**
 * Workflows of a space (Phase 10a): rules "when a page event happens and the conditions hold, run the actions". Administrators of the space
 * create, switch on/off, edit and delete them and read the run history. Runs happen on the server, asynchronously.
 */
const { t, te } = useI18n()
const route = useRoute()
const toast = useToast()
const confirm = useConfirm()
const locale = useLocaleStore()

const key = computed(() => String(route.params.key))
const space = ref<Space | null>(null)
const workflows = ref<Workflow[]>([])
const triggers = ref<string[]>([])
const loading = ref(true)
const editing = ref(false)
const editingId = ref<Workflow | null>(null)
const saving = ref(false)
const form = ref({
  name: '',
  enabled: true,
  trigger: 'content.created',
  staleDays: null as number | null,
  scheduleCron: null as string | null,
  conditionsMatchAll: true,
  conditions: [] as WfCondition[],
  actions: [] as WfAction[],
  elseActions: [] as WfAction[],
})
const runsOf = ref<Workflow | null>(null)
const runs = ref<WorkflowRun[]>([])
const webhooks = ref<Webhook[]>([])
const pageFields = ref<PageFieldColumn[]>([])
const pageFieldLabels = computed(() => Object.fromEntries(pageFields.value.map((f) => [f.id, f.name])))
const webhookNames = computed(() => Object.fromEntries(webhooks.value.map((h) => [h.id, h.name])))
const saveError = ref<unknown>(null)
const actionCatalogOpen = ref(false)
type ReorderKind = 'conditions' | 'actions' | 'elseActions'
let dragFrom: { kind: ReorderKind; index: number } | null = null

const fail = (e: unknown) => toast.add({ severity: 'error', summary: errorMessage(e, t, te), life: 6000 })
const isAdmin = computed(() => !!space.value?.rights.canAdminister)
const triggerLabel = (tr: string, days: number | null = null, cron: string | null = null) => {
  if (tr === 'content.stale') return t('workflows.triggers.content_stale', { n: days ?? '…' })
  if (tr === 'schedule.cron') return t('workflows.triggers.schedule_cron', { cron: cron ?? '…' })
  return t(`workflows.triggers.${tr.replace('.', '_')}`)
}
const showFlow = ref<string | null>(null)
const when = (iso: string) => formatDate(iso, locale.locale, { dateStyle: 'medium', timeStyle: 'short' })

async function load() {
  loading.value = true
  try {
    space.value = (await wikiApi.space(key.value)).value
    if (space.value.rights.canAdminister) {
      const [list, catalog] = await Promise.all([workflowsApi.list(key.value), workflowsApi.catalog()])
      workflows.value = list
      triggers.value = catalog.triggers
      await loadPageFields()
    }
  } catch (e) {
    fail(e)
  } finally {
    loading.value = false
  }
}
onMounted(load)
watch(key, load)

const emptyAction = (): WfAction => ({ type: 'AddLabel', label: '', recipients: null, message: null, webhookId: null, approvalNote: null, approvalMode: 'All', approvalUserIds: [], approvalGroupIds: null })

async function loadWebhooks() {
  try {
    webhooks.value = await webhooksApi.list()
  } catch {
    webhooks.value = []
  }
}

function openEditor(w: Workflow | null) {
  saveError.value = null
  editingId.value = w
  form.value = w
  ? {
      name: w.name,
      enabled: w.enabled,
      trigger: w.trigger,
      staleDays: w.staleDays,
      scheduleCron: w.scheduleCron,
      conditionsMatchAll: w.conditionsMatchAll,
      conditions: w.conditions.map((c) => ({ ...c })),
      actions: w.actions.map((a) => ({ ...a })),
      elseActions: w.elseActions.map((a) => ({ ...a })),
    }
    : { name: '', enabled: true, trigger: 'content.created', staleDays: null, scheduleCron: null, conditionsMatchAll: true, conditions: [], actions: [emptyAction()], elseActions: [] }
  editing.value = true
  void loadWebhooks()
  void loadPageFields()
}

async function loadPageFields() {
  try {
    pageFields.value = (await wikiApi.spacePageFields(key.value)).value.fields ?? []
  } catch {
    pageFields.value = []
  }
}

function triggerChanged() {
  form.value.staleDays = form.value.trigger === 'content.stale' ? (form.value.staleDays ?? 90) : null
  form.value.scheduleCron = form.value.trigger === 'schedule.cron' ? (form.value.scheduleCron ?? '0 9 * * *') : null
  if (form.value.trigger === 'schedule.cron') {
    form.value.conditions = []
    form.value.elseActions = []
    form.value.actions = form.value.actions.filter((a) => a.type === 'CallWebhook')
    if (form.value.actions.length === 0) form.value.actions = [{ ...emptyAction(), type: 'CallWebhook', label: null }]
  }
  const allowed = new Set(fieldsForTrigger(form.value.trigger))
  form.value.conditions = form.value.conditions.filter((c) => allowed.has(c.field))
  for (const a of form.value.actions) {
    if (a.type === 'Notify' && a.recipients && !recipientsForTrigger(form.value.trigger).includes(a.recipients)) {
      a.recipients = recipientsForTrigger(form.value.trigger)[0]!
    }
  }
}

const fields = computed(() => fieldsForTrigger(form.value.trigger))
const notifyRecipients = computed(() => recipientsForTrigger(form.value.trigger))
const subjectHint = computed(() => (isTaskTrigger(form.value.trigger) ? t('workflows.subjectTask') : t('workflows.page')))

function addCondition() {
  const f = fields.value[0] ?? 'Title'
  const value = f === 'PageCustomField' && pageFields.value[0] ? formatPageCustomFieldCondition(pageFields.value[0].id, '') : ''
  form.value.conditions.push({ field: f, operator: OPERATORS[f][0]!, value })
}

function fieldChanged(c: WfCondition) {
  c.operator = OPERATORS[c.field][0]!
  if (c.field === 'PageCustomField') {
    c.value = pageFields.value[0] ? formatPageCustomFieldCondition(pageFields.value[0].id, '') : '|'
  } else if (c.field === 'ContentType') {
    c.value = 'page'
  } else if (c.field === 'TaskPriority') {
    c.value = 'Normal'
  } else if (c.field === 'TaskLifecycle') {
    c.value = 'Open'
  } else {
    c.value = ''
  }
}

function operatorChanged(c: WfCondition) {
  if (c.field === 'PageCustomField' && c.operator === 'Has') {
    setCustomCompare(c, '')
  }
}

function customFieldIdOf(c: WfCondition) {
  return parsePageCustomFieldCondition(c.value)?.fieldId ?? ''
}

function setCustomFieldId(c: WfCondition, fieldId: string) {
  const compare = parsePageCustomFieldCondition(c.value)?.compare ?? ''
  c.value = formatPageCustomFieldCondition(fieldId, compare)
}

function customCompareOf(c: WfCondition) {
  return parsePageCustomFieldCondition(c.value)?.compare ?? ''
}

function setCustomCompare(c: WfCondition, text: string) {
  const fieldId = customFieldIdOf(c)
  c.value = formatPageCustomFieldCondition(fieldId, text)
}

function pageFieldColumn(c: WfCondition) {
  return pageFields.value.find((f) => f.id === customFieldIdOf(c))
}

function customFieldValueOptions(col: PageFieldColumn | undefined) {
  if (!col) return []
  if (col.type === 'Select') return col.options.map((o) => ({ label: o.label, value: o.id }))
  if (col.type === 'Checkbox') {
    return [
      { label: t('common.yes'), value: 'true' },
      { label: t('common.no'), value: 'false' },
    ]
  }
  return []
}

function addAction() {
  form.value.actions.push(emptyAction())
}

function addElseAction() {
  form.value.elseActions.push(emptyAction())
}

function actionChanged(a: WfAction) {
  if (a.type === 'AddLabel') Object.assign(a, { recipients: null, message: null, webhookId: null, approvalNote: null, approvalMode: null, approvalUserIds: null, approvalGroupIds: null, label: a.label ?? '' })
  else if (a.type === 'Notify') Object.assign(a, { label: null, webhookId: null, approvalNote: null, approvalMode: null, approvalUserIds: null, approvalGroupIds: null, recipients: a.recipients ?? recipientsForTrigger(form.value.trigger)[0], message: a.message ?? '' })
  else if (a.type === 'CallWebhook') Object.assign(a, { label: null, recipients: null, message: null, approvalNote: null, approvalMode: null, approvalUserIds: null, approvalGroupIds: null, webhookId: a.webhookId ?? webhooks.value[0]?.id ?? null })
  else Object.assign(a, { label: null, recipients: null, message: null, webhookId: null, approvalNote: a.approvalNote ?? '', approvalMode: a.approvalMode ?? 'All', approvalUserIds: a.approvalUserIds ?? [], approvalGroupIds: null })
}

function pickApprovalUser(a: WfAction, s: { subjectType: string; subjectId: string | null }) {
  if (s.subjectType !== 'User' || !s.subjectId) return
  a.approvalUserIds ??= []
  if (!a.approvalUserIds.includes(s.subjectId) && a.approvalUserIds.length < 10) a.approvalUserIds.push(s.subjectId)
}

function actionValid(a: WfAction) {
  if (a.type === 'AddLabel') return !!a.label?.trim() && !/\s/.test(a.label.trim())
  if (a.type === 'Notify') return !!a.message?.trim()
  if (a.type === 'RequestApproval') return (a.approvalUserIds?.length ?? 0) > 0
  return !!a.webhookId
}

function serializeAction(a: WfAction) {
  if (a.type === 'AddLabel') return { type: a.type, label: a.label!.trim(), recipients: null, message: null, webhookId: null, approvalNote: null, approvalMode: null, approvalUserIds: null, approvalGroupIds: null }
  if (a.type === 'Notify') return { type: a.type, label: null, recipients: a.recipients, message: a.message!.trim(), webhookId: null, approvalNote: null, approvalMode: null, approvalUserIds: null, approvalGroupIds: null }
  if (a.type === 'RequestApproval') return { type: a.type, label: null, recipients: null, message: null, webhookId: null, approvalNote: a.approvalNote?.trim() || null, approvalMode: a.approvalMode, approvalUserIds: a.approvalUserIds ?? [], approvalGroupIds: null }
  return { type: a.type, label: null, recipients: null, message: null, webhookId: a.webhookId, approvalNote: null, approvalMode: null, approvalUserIds: null, approvalGroupIds: null }
}

function onDragStart(kind: ReorderKind, index: number, e: DragEvent) {
  dragFrom = { kind, index }
  e.dataTransfer?.setData('text/plain', `${kind}:${index}`)
  if (e.dataTransfer) e.dataTransfer.effectAllowed = 'move'
}

function onDrop(kind: ReorderKind, toIndex: number) {
  if (!dragFrom || dragFrom.kind !== kind) return
  const from = dragFrom.index
  dragFrom = null
  if (from === toIndex) return
  const insertAt = toIndex > from ? toIndex - 1 : toIndex
  if (kind === 'conditions') {
    const [item] = form.value.conditions.splice(from, 1)
    if (item) form.value.conditions.splice(insertAt, 0, item)
  } else if (kind === 'actions') {
    const [item] = form.value.actions.splice(from, 1)
    if (item) form.value.actions.splice(insertAt, 0, item)
  } else {
    const [item] = form.value.elseActions.splice(from, 1)
    if (item) form.value.elseActions.splice(insertAt, 0, item)
  }
}

const valid = computed(
  () =>
    form.value.name.trim() !== '' &&
    (form.value.trigger !== 'content.stale' || (!!form.value.staleDays && form.value.staleDays >= 1 && form.value.staleDays <= 3650)) &&
    (form.value.trigger !== 'schedule.cron' || !!form.value.scheduleCron?.trim()) &&
    form.value.actions.length > 0 &&
    form.value.conditions.every((c) => conditionValueValid(c)) &&
    form.value.actions.every(actionValid) &&
    form.value.elseActions.every(actionValid),
)

async function save() {
  if (!valid.value) return
  saving.value = true
  saveError.value = null
  const body = {
    name: form.value.name.trim(),
    enabled: form.value.enabled,
    trigger: form.value.trigger,
    staleDays: form.value.trigger === 'content.stale' ? form.value.staleDays : null,
    scheduleCron: form.value.trigger === 'schedule.cron' ? (form.value.scheduleCron?.trim() || null) : null,
    conditionsMatchAll: form.value.conditionsMatchAll,
    conditions: form.value.conditions.map((c) => ({ ...c, value: c.value.trim() })),
    actions: form.value.actions.map(serializeAction),
    elseActions: form.value.elseActions.map(serializeAction),
  }
  try {
    if (editingId.value) await workflowsApi.update(editingId.value, body)
    else await workflowsApi.create(key.value, body)
    editing.value = false
    await load()
  } catch (e) {
    saveError.value = e
    fail(e)
  } finally {
    saving.value = false
  }
}

async function toggle(w: Workflow) {
  try {
    await workflowsApi.update(w, {
      name: w.name,
      enabled: !w.enabled,
      trigger: w.trigger,
      staleDays: w.staleDays,
      scheduleCron: w.scheduleCron,
      conditionsMatchAll: w.conditionsMatchAll,
      conditions: w.conditions,
      actions: w.actions,
      elseActions: w.elseActions,
    })
    await load()
  } catch (e) {
    fail(e)
  }
}

function removeWorkflow(w: Workflow) {
  confirm.require({
    header: t('common.confirmTitle'),
    message: t('workflows.confirmDelete', { name: w.name }),
    acceptLabel: t('common.yes'),
    rejectLabel: t('common.no'),
    accept: async () => {
      try {
        await workflowsApi.remove(w.id)
        await load()
      } catch (e) {
        fail(e)
      }
    },
  })
}

async function showRuns(w: Workflow) {
  runsOf.value = w
  runs.value = []
  try {
    runs.value = await workflowsApi.runs(w.id)
  } catch (e) {
    fail(e)
  }
}

const runDescription = (m: string) => describeWorkflowRunMessage(m, t, te)

function runHelpSteps(helpCode: string | null) {
  if (!helpCode) return []
  const steps: string[] = []
  for (let i = 1; i <= 6; i++) {
    const key = `errorHelp.${helpCode}.${i}`
    if (!te(key)) break
    steps.push(t(key))
  }
  return steps
}
</script>

<template>
  <section class="workflows" data-testid="workflows">
    <header class="head">
      <h1>{{ t('workflows.spaceTitle', { name: space?.name ?? key }) }}</h1>
      <Button v-if="isAdmin" icon="pi pi-plus" :label="t('workflows.new')" data-testid="new-workflow" @click="openEditor(null)" />
    </header>

    <p v-if="!loading && !isAdmin" class="muted" role="alert" data-testid="not-admin">{{ t('workflows.adminOnly') }}</p>
    <p v-else-if="!loading && workflows.length === 0" class="muted" data-testid="no-workflows">{{ t('workflows.none') }}</p>

    <ul class="list">
      <li v-for="w in workflows" :key="w.id" class="item" data-testid="workflow">
        <div class="main">
          <strong dir="auto">{{ w.name }}</strong>
          <span class="state" :class="{ on: w.enabled }">{{ w.enabled ? t('workflows.enabled') : t('workflows.disabled') }}</span>
          <span class="muted">{{ t('workflows.when') }} {{ triggerLabel(w.trigger, w.staleDays, w.scheduleCron) }} · {{ t('workflows.summary', { conditions: w.conditions.length, actions: w.actions.length }) }}</span>
        </div>
        <div class="buttons">
          <Button size="small" text :label="w.enabled ? t('workflows.turnOff') : t('workflows.turnOn')" data-testid="toggle-workflow" @click="toggle(w)" />
          <Button size="small" text icon="pi pi-sitemap" :label="showFlow === w.id ? t('workflows.hideFlow') : t('workflows.showFlow')" :aria-expanded="showFlow === w.id" data-testid="toggle-flow" @click="showFlow = showFlow === w.id ? null : w.id" />
          <Button size="small" text icon="pi pi-history" :label="t('workflows.runs')" data-testid="show-runs" @click="showRuns(w)" />
          <Button size="small" text icon="pi pi-pencil" :label="t('common.edit')" data-testid="edit-workflow" @click="openEditor(w)" />
          <Button size="small" text severity="danger" icon="pi pi-trash" :aria-label="t('common.delete')" data-testid="delete-workflow" @click="removeWorkflow(w)" />
        </div>
        <WorkflowFlow
          v-if="showFlow === w.id"
          class="flowbox"
          variant="stack"
          :trigger="w.trigger"
          :stale-days="w.staleDays"
          :conditions-match-all="w.conditionsMatchAll"
          :conditions="w.conditions"
          :actions="w.actions"
          :else-actions="w.elseActions"
          :page-field-labels="pageFieldLabels"
          :webhook-names="webhookNames"
        />
      </li>
    </ul>

    <Dialog v-model:visible="editing" modal :header="editingId ? t('workflows.edit') : t('workflows.new')" :style="{ inlineSize: 'min(56rem, 95vw)' }">
      <form class="designer-layout" @submit.prevent="save">
        <div class="designer-main form">
        <ErrorHelp v-if="saveError" :error="saveError" />
        <label for="wf-name">{{ t('workflows.name') }}</label>
        <InputText id="wf-name" v-model="form.name" maxlength="200" dir="auto" data-testid="wf-name" />
        <label class="check"><input v-model="form.enabled" type="checkbox" data-testid="wf-enabled" /> {{ t('workflows.enabled') }}</label>

        <label for="wf-trigger">{{ t('workflows.trigger') }}</label>
        <select id="wf-trigger" v-model="form.trigger" data-testid="wf-trigger" @change="triggerChanged">
          <option v-for="tr in triggers" :key="tr" :value="tr">{{ triggerLabel(tr) }}</option>
        </select>
        <template v-if="form.trigger === 'content.stale'">
          <label for="wf-days">{{ t('workflows.staleDays') }}</label>
          <input id="wf-days" v-model.number="form.staleDays" type="number" min="1" max="3650" data-testid="wf-stale-days" />
          <p class="muted">{{ t('workflows.staleHint') }}</p>
        </template>
        <template v-else-if="form.trigger === 'schedule.cron'">
          <label for="wf-cron">{{ t('workflows.scheduleCron') }}</label>
          <InputText id="wf-cron" v-model="form.scheduleCron" dir="ltr" maxlength="100" data-testid="wf-schedule-cron" />
          <p class="muted">{{ t('workflows.scheduleCronHint') }}</p>
        </template>

        <fieldset v-if="form.trigger !== 'schedule.cron'">
          <legend>{{ t('workflows.conditions') }}</legend>
          <div class="cond-mode">
            <label class="check"><input v-model="form.conditionsMatchAll" type="radio" :value="true" data-testid="wf-cond-all" /> {{ t('workflows.conditionsAll') }}</label>
            <label class="check"><input v-model="form.conditionsMatchAll" type="radio" :value="false" data-testid="wf-cond-any" /> {{ t('workflows.conditionsAny') }}</label>
          </div>
          <p v-if="form.conditions.length === 0" class="muted">{{ t('workflows.noConditions') }}</p>
          <div
            v-for="(c, i) in form.conditions"
            :key="i"
            class="row"
            data-testid="wf-condition"
            draggable="true"
            @dragstart="onDragStart('conditions', i, $event)"
            @dragover.prevent
            @drop.prevent="onDrop('conditions', i)"
          >
            <span class="drag" :aria-label="t('workflows.dragHandle')" title="⋮⋮">⋮⋮</span>
            <select v-model="c.field" :aria-label="t('workflows.field')" @change="fieldChanged(c)">
              <option v-for="f in fields" :key="f" :value="f">{{ t(`workflows.fields.${f}`) }}</option>
            </select>
            <select v-model="c.operator" :aria-label="t('workflows.operator')" @change="operatorChanged(c)">
              <option v-for="o in OPERATORS[c.field]" :key="o" :value="o">{{ t(`workflows.operators.${o}`) }}</option>
            </select>
            <template v-if="c.field === 'PageCustomField'">
              <select
                v-if="pageFields.length"
                :value="customFieldIdOf(c)"
                :aria-label="t('workflows.pageFieldPick')"
                data-testid="wf-page-field"
                @change="setCustomFieldId(c, ($event.target as HTMLSelectElement).value)"
              >
                <option v-for="f in pageFields" :key="f.id" :value="f.id">{{ f.name }}</option>
              </select>
              <span v-else class="muted">{{ t('workflows.noPageFields') }}</span>
              <template v-if="c.operator !== 'Has'">
                <select
                  v-if="customFieldValueOptions(pageFieldColumn(c)).length"
                  :value="customCompareOf(c)"
                  :aria-label="t('workflows.value')"
                  data-testid="wf-condition-value"
                  @change="setCustomCompare(c, ($event.target as HTMLSelectElement).value)"
                >
                  <option v-for="o in customFieldValueOptions(pageFieldColumn(c))" :key="o.value" :value="o.value">{{ o.label }}</option>
                </select>
                <InputText
                  v-else
                  :model-value="customCompareOf(c)"
                  maxlength="200"
                  dir="auto"
                  :aria-label="t('workflows.value')"
                  data-testid="wf-condition-value"
                  @update:model-value="setCustomCompare(c, String($event ?? ''))"
                />
              </template>
            </template>
            <select v-else-if="c.field === 'ContentType'" v-model="c.value" :aria-label="t('workflows.value')" data-testid="wf-condition-value">
              <option value="page">{{ t('search.facets.page') }}</option>
              <option value="blogpost">{{ t('search.facets.blogpost') }}</option>
            </select>
            <select v-else-if="c.field === 'TaskPriority'" v-model="c.value" :aria-label="t('workflows.value')" data-testid="wf-condition-value">
              <option v-for="p in ['Lowest', 'Low', 'Normal', 'High', 'Highest']" :key="p" :value="p">{{ p }}</option>
            </select>
            <select v-else-if="c.field === 'TaskLifecycle'" v-model="c.value" :aria-label="t('workflows.value')" data-testid="wf-condition-value">
              <option value="Open">{{ t('workflows.taskLifecycle.Open') }}</option>
              <option value="Done">{{ t('workflows.taskLifecycle.Done') }}</option>
            </select>
            <InputText v-else v-model="c.value" maxlength="200" dir="auto" :aria-label="t('workflows.value')" data-testid="wf-condition-value" />
            <Button type="button" text rounded severity="danger" icon="pi pi-times" :aria-label="t('common.delete')" @click="form.conditions.splice(i, 1)" />
          </div>
          <Button type="button" size="small" severity="secondary" outlined icon="pi pi-plus" :label="t('workflows.addCondition')" data-testid="add-condition" :disabled="form.conditions.length >= 10" @click="addCondition" />
        </fieldset>

        <details class="catalog" :open="actionCatalogOpen" @toggle="actionCatalogOpen = ($event.target as HTMLDetailsElement).open">
          <summary>{{ t('workflows.actionCatalog') }}</summary>
          <ul class="catalog-list">
            <li v-for="kind in ['AddLabel', 'Notify', 'CallWebhook', 'RequestApproval']" :key="kind">
              <strong>{{ t(`workflows.actionTypes.${kind}`) }}</strong>
              <span class="muted">{{ t(`workflows.actionHelp.${kind}`) }}</span>
            </li>
          </ul>
          <p class="muted catalog-webhook">{{ t('workflows.webhookAdminHint') }}</p>
        </details>

        <fieldset>
          <legend>{{ t('workflows.actions') }}</legend>
          <div
            v-for="(a, i) in form.actions"
            :key="i"
            class="row"
            data-testid="wf-action"
            draggable="true"
            @dragstart="onDragStart('actions', i, $event)"
            @dragover.prevent
            @drop.prevent="onDrop('actions', i)"
          >
            <span class="drag" :aria-label="t('workflows.dragHandle')" title="⋮⋮">⋮⋮</span>
            <select v-model="a.type" :aria-label="t('workflows.actionType')" data-testid="wf-action-type" @change="actionChanged(a)">
              <option value="AddLabel">{{ t('workflows.actionTypes.AddLabel') }}</option>
              <option value="Notify">{{ t('workflows.actionTypes.Notify') }}</option>
              <option value="CallWebhook">{{ t('workflows.actionTypes.CallWebhook') }}</option>
              <option value="RequestApproval">{{ t('workflows.actionTypes.RequestApproval') }}</option>
            </select>
            <InputText v-if="a.type === 'AddLabel'" v-model="a.label" maxlength="100" :placeholder="t('workflows.labelName')" :aria-label="t('workflows.labelName')" data-testid="wf-action-label" />
            <template v-else-if="a.type === 'Notify'">
              <select v-model="a.recipients" :aria-label="t('workflows.recipientsLabel')">
                <option v-for="r in notifyRecipients" :key="r" :value="r">{{ t(`workflows.recipients.${r}`) }}</option>
              </select>
              <InputText v-model="a.message" maxlength="200" dir="auto" :placeholder="t('workflows.message')" :aria-label="t('workflows.message')" data-testid="wf-action-message" />
            </template>
            <template v-else-if="a.type === 'CallWebhook'">
              <select v-model="a.webhookId" :aria-label="t('workflows.webhookPick')" data-testid="wf-action-webhook">
                <option v-if="webhooks.length === 0" disabled :value="null">{{ t('workflows.noWebhooks') }}</option>
                <option v-for="h in webhooks" :key="h.id" :value="h.id">{{ h.name }}</option>
              </select>
            </template>
            <template v-else>
              <select v-model="a.approvalMode" :aria-label="t('approvals.rule')">
                <option value="All">{{ t('approvals.modes.All') }}</option>
                <option value="Any">{{ t('approvals.modes.Any') }}</option>
              </select>
              <InputText v-model="a.approvalNote" maxlength="500" dir="auto" :placeholder="t('workflows.approvalNote')" :aria-label="t('workflows.approvalNote')" />
              <PrincipalPicker :input-id="`wf-appr-${i}`" users-only @pick="pickApprovalUser(a, $event)" />
              <span class="muted">{{ (a.approvalUserIds?.length ?? 0) }}/10</span>
            </template>
            <Button type="button" text rounded severity="danger" icon="pi pi-times" :aria-label="t('common.delete')" :disabled="form.actions.length <= 1" @click="form.actions.splice(i, 1)" />
          </div>
          <Button type="button" size="small" severity="secondary" outlined icon="pi pi-plus" :label="t('workflows.addAction')" data-testid="add-action" :disabled="form.actions.length >= 5" @click="addAction" />
        </fieldset>

        <fieldset>
          <legend>{{ t('workflows.elseActions') }}</legend>
          <p class="muted">{{ t('workflows.elseHint') }}</p>
          <div
            v-for="(a, i) in form.elseActions"
            :key="i"
            class="row"
            data-testid="wf-else-action"
            draggable="true"
            @dragstart="onDragStart('elseActions', i, $event)"
            @dragover.prevent
            @drop.prevent="onDrop('elseActions', i)"
          >
            <span class="drag" :aria-label="t('workflows.dragHandle')" title="⋮⋮">⋮⋮</span>
            <select v-model="a.type" :aria-label="t('workflows.actionType')" @change="actionChanged(a)">
              <option value="AddLabel">{{ t('workflows.actionTypes.AddLabel') }}</option>
              <option value="Notify">{{ t('workflows.actionTypes.Notify') }}</option>
              <option value="CallWebhook">{{ t('workflows.actionTypes.CallWebhook') }}</option>
              <option value="RequestApproval">{{ t('workflows.actionTypes.RequestApproval') }}</option>
            </select>
            <InputText v-if="a.type === 'AddLabel'" v-model="a.label" maxlength="100" :placeholder="t('workflows.labelName')" :aria-label="t('workflows.labelName')" />
            <template v-else-if="a.type === 'Notify'">
              <select v-model="a.recipients" :aria-label="t('workflows.recipientsLabel')">
                <option v-for="r in notifyRecipients" :key="r" :value="r">{{ t(`workflows.recipients.${r}`) }}</option>
              </select>
              <InputText v-model="a.message" maxlength="200" dir="auto" :placeholder="t('workflows.message')" :aria-label="t('workflows.message')" />
            </template>
            <template v-else-if="a.type === 'CallWebhook'">
              <select v-model="a.webhookId" :aria-label="t('workflows.webhookPick')">
                <option v-if="webhooks.length === 0" disabled :value="null">{{ t('workflows.noWebhooks') }}</option>
                <option v-for="h in webhooks" :key="h.id" :value="h.id">{{ h.name }}</option>
              </select>
            </template>
            <template v-else>
              <select v-model="a.approvalMode" :aria-label="t('approvals.rule')">
                <option value="All">{{ t('approvals.modes.All') }}</option>
                <option value="Any">{{ t('approvals.modes.Any') }}</option>
              </select>
              <InputText v-model="a.approvalNote" maxlength="500" dir="auto" :placeholder="t('workflows.approvalNote')" :aria-label="t('workflows.approvalNote')" />
              <PrincipalPicker :input-id="`wf-appr-${i}`" users-only @pick="pickApprovalUser(a, $event)" />
              <span class="muted">{{ (a.approvalUserIds?.length ?? 0) }}/10</span>
            </template>
            <Button type="button" text rounded severity="danger" icon="pi pi-times" :aria-label="t('common.delete')" @click="form.elseActions.splice(i, 1)" />
          </div>
          <Button type="button" size="small" severity="secondary" outlined icon="pi pi-plus" :label="t('workflows.addElseAction')" data-testid="add-else-action" :disabled="form.elseActions.length >= 5" @click="addElseAction" />
        </fieldset>

        <Button type="submit" :label="t('common.save')" :loading="saving" :disabled="!valid" data-testid="save-workflow" />
        </div>
        <aside class="designer-canvas" :aria-label="t('workflows.flow')">
          <h3>{{ t('workflows.flowCanvas') }}</h3>
          <WorkflowFlow
            variant="canvas"
            :trigger="form.trigger"
            :stale-days="form.staleDays"
            :conditions-match-all="form.conditionsMatchAll"
            :conditions="form.conditions"
            :actions="form.actions"
            :else-actions="form.elseActions"
            :page-field-labels="pageFieldLabels"
            :webhook-names="webhookNames"
          />
        </aside>
      </form>
    </Dialog>

    <Dialog :visible="!!runsOf" modal :header="t('workflows.runsOf', { name: runsOf?.name ?? '' })" :style="{ inlineSize: 'min(48rem, 95vw)' }" @update:visible="runsOf = null">
      <p v-if="runs.length === 0" class="muted" data-testid="no-runs">{{ t('workflows.noRuns') }}</p>
      <table v-else class="runs">
        <thead>
          <tr>
            <th scope="col">{{ t('workflows.time') }}</th>
            <th scope="col">{{ t('workflows.subject') }}</th>
            <th scope="col">{{ t('common.status') }}</th>
            <th scope="col">{{ t('workflows.result') }}</th>
          </tr>
        </thead>
        <tbody>
          <tr v-for="r in runs" :key="r.id" data-testid="run">
            <td>{{ when(r.startedAt) }}</td>
            <td dir="auto">{{ r.contentTitle ?? '—' }}</td>
            <td><span class="badge" :class="r.status.toLowerCase()">{{ t(`workflows.status.${r.status}`) }}</span><span v-if="r.attempts > 1" class="muted"> ×{{ r.attempts }}</span></td>
            <td dir="auto">
              <span>{{ runDescription(r.message).text }}</span>
              <ul v-if="runHelpSteps(runDescription(r.message).helpCode).length" class="run-help">
                <li v-for="(step, i) in runHelpSteps(runDescription(r.message).helpCode)" :key="i">{{ step }}</li>
              </ul>
            </td>
          </tr>
        </tbody>
      </table>
    </Dialog>
  </section>
</template>

<style scoped>
.workflows { display: grid; gap: var(--raavi-space-3); max-inline-size: 60rem; }
.head { display: flex; justify-content: space-between; gap: var(--raavi-space-3); flex-wrap: wrap; align-items: center; }
h1 { margin: 0; font-size: 1.5rem; }
.list { list-style: none; margin: 0; padding: 0; display: grid; gap: var(--raavi-space-2); }
.item { display: flex; justify-content: space-between; gap: var(--raavi-space-3); flex-wrap: wrap; padding: var(--raavi-space-3); border: 1px solid var(--raavi-border); border-radius: var(--raavi-radius-sm); }
.main { display: grid; gap: 0.2rem; min-inline-size: 0; }
.state { font-size: 0.8rem; color: var(--raavi-text-muted); }
.state.on { color: var(--raavi-success, #15803d); }
.flowbox { inline-size: 100%; }
.designer-layout { display: grid; gap: var(--raavi-space-3); }
@media (min-width: 48rem) {
  .designer-layout { grid-template-columns: minmax(0, 1.1fr) minmax(12rem, 0.9fr); align-items: start; }
  .designer-canvas { position: sticky; inset-block-start: 0; }
}
.designer-canvas h3 { margin: 0 0 0.5rem; font-size: 0.95rem; }
.catalog { border: 1px solid var(--raavi-border); border-radius: var(--raavi-radius-sm); padding: var(--raavi-space-2); }
.catalog-list { margin: 0.5rem 0 0; padding-inline-start: 1.1rem; display: grid; gap: 0.5rem; }
.catalog-list li { display: grid; gap: 0.15rem; }
.catalog-webhook { margin: 0.75rem 0 0; font-size: 0.85rem; }
.run-help { margin: 0.35rem 0 0; padding-inline-start: 1.1rem; font-size: 0.85rem; color: var(--raavi-text-muted); }
.form input[type='number'] { font: inherit; padding: 0.35rem; max-inline-size: 8rem; }
.buttons { display: flex; flex-wrap: wrap; gap: 0.25rem; align-items: center; }
.form { display: grid; gap: var(--raavi-space-2); }
.form select, .row select { font: inherit; padding: 0.35rem; }
.check { display: flex; gap: 0.5rem; align-items: center; }
fieldset { border: 1px solid var(--raavi-border); border-radius: var(--raavi-radius-sm); display: grid; gap: var(--raavi-space-2); padding: var(--raavi-space-2); }
.cond-mode { display: flex; flex-wrap: wrap; gap: var(--raavi-space-2); }
.row { display: flex; gap: var(--raavi-space-2); flex-wrap: wrap; align-items: center; }
.drag { cursor: grab; color: var(--raavi-text-muted); user-select: none; padding-inline: 0.15rem; }
.row :deep(input[type='text']), .row :deep(.p-inputtext) { flex: 1 1 10rem; }
.runs { inline-size: 100%; border-collapse: collapse; }
.runs th, .runs td { padding: 0.35rem 0.5rem; border-block-end: 1px solid var(--raavi-border); text-align: start; overflow-wrap: anywhere; }
.badge { padding: 0.1rem 0.5rem; border-radius: 999px; font-size: 0.8rem; background: var(--raavi-surface-muted, #eee); }
.badge.succeeded { color: #166534; background: #dcfce7; }
.badge.failed { color: #991b1b; background: #fee2e2; }
.muted { color: var(--raavi-text-muted); margin: 0; }
</style>
