<script setup lang="ts">
import { computed, onBeforeUnmount, onMounted, ref, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import { useConfirm } from 'primevue/useconfirm'
import { useToast } from 'primevue/usetoast'
import Button from 'primevue/button'
import Dialog from 'primevue/dialog'
import InputText from 'primevue/inputtext'
import Password from 'primevue/password'
import Textarea from 'primevue/textarea'
import Checkbox from 'primevue/checkbox'
import RadioButton from 'primevue/radiobutton'
import Select from 'primevue/select'
import ProgressBar from 'primevue/progressbar'
import Tag from 'primevue/tag'
import Message from 'primevue/message'
import DataTable from 'primevue/datatable'
import Column from 'primevue/column'
import {
  isActive, migrationApi, needsToken, parseKeyMap, parseSpaces,
  type MigrationEvent, type MigrationFailedPage, type MigrationJob, type MigrationJobOptions, type MigrationReport, type MigrationStatus,
} from '@/core/api/migration'
import { jiraLinksApi } from '@/core/api/integrations'
import { errorMessage } from '@/core/api/errors'
import { formatDate } from '@/core/i18n/locales'
import { useLocaleStore } from '@/stores/locale'
import MigrationReportPanel from './MigrationReportPanel.vue'
import Steps from 'primevue/steps'
import { keyMapSuggestionLines, mergeKeyMapText } from '@/core/api/migrationKeyMap'
import { TECHNICAL_HELP_PATH } from '@/app/helpUrls'

const { t, te } = useI18n()
const toast = useToast()
const confirm = useConfirm()
const locale = useLocaleStore()

const jobs = ref<MigrationJob[]>([])
const loading = ref(true)
const selected = ref<MigrationJob | null>(null)
const report = ref<MigrationReport | null>(null)
const events = ref<MigrationEvent[]>([])
const busy = ref(false)

// New migration form. The token is only ever held in this component while the form is open.
const createOpen = ref(false)
const url = ref('')
const token = ref('')
const mode = ref<'dry' | 'import'>('dry')
const spacesText = ref('')
const keyMapText = ref('')
const userMapText = ref('')
const reconvert = ref(false)
const mapUsersByEmail = ref(false)
const restartToken = ref('')
const connUrl = ref('')
const connToken = ref('')
const connHasToken = ref(false)
const connSaving = ref(false)
const connLastDeltaSync = ref<string | null>(null)
const syncSpacesText = ref('')
const syncKeyMapText = ref('')
const syncBusy = ref(false)
const syncToken = ref('')
const jiraConnectors = ref<{ id: string; name: string }[]>([])
const jiraConnectorId = ref<string | null>(null)
const importJiraLinks = ref(false)
const jiraProjectKeysText = ref('')
const spacePermissionsXmlPath = ref('')
const failedPages = ref<MigrationFailedPage[]>([])
const editOpen = ref(false)
const MIGRATION_URL_KEY = 'raavi.migration.lastUrl'
const wizardStep = ref(0)

const wizardItems = computed(() => [
  { label: t('migration.wizard.source') },
  { label: t('migration.wizard.mode') },
  { label: t('migration.wizard.spaces') },
  { label: t('migration.wizard.people') },
  { label: t('migration.wizard.finish') },
])

const canWizardNext = computed(() => {
  if (wizardStep.value === 0) return url.value.trim().length > 0 && token.value.trim().length > 0
  return true
})

async function loadConnection() {
  try {
    const c = await migrationApi.connection()
    connUrl.value = c.baseUrl
    connHasToken.value = c.hasToken
    connLastDeltaSync.value = c.lastDeltaSyncAt ?? null
    syncSpacesText.value = c.syncSpaces?.join(', ') ?? ''
    syncKeyMapText.value = c.syncKeyMap ? Object.entries(c.syncKeyMap).map(([k, v]) => `${k}=${v}`).join('\n') : ''
  } catch {
    connUrl.value = ''
    connHasToken.value = false
    connLastDeltaSync.value = null
    syncSpacesText.value = ''
    syncKeyMapText.value = ''
  }
}

function modeLabel(mode: MigrationJob['mode']) {
  if (mode === 'DryRun') return t('migration.modeDry')
  if (mode === 'DeltaExecute') return t('migration.modeDelta')
  return t('migration.modeImport')
}

async function saveSyncSettings() {
  syncBusy.value = true
  try {
    const c = await migrationApi.saveSyncSettings({ spaces: parseSpaces(syncSpacesText.value), keyMap: parseKeyMap(syncKeyMapText.value) })
    connLastDeltaSync.value = c.lastDeltaSyncAt ?? null
    syncSpacesText.value = c.syncSpaces?.join(', ') ?? syncSpacesText.value
    toast.add({ severity: 'success', summary: t('migration.sync.settingsSaved'), life: 3000 })
  } catch (e) {
    fail(e)
  } finally {
    syncBusy.value = false
  }
}

async function syncNow() {
  if (!connHasToken.value && !syncToken.value.trim()) {
    toast.add({ severity: 'warn', summary: t('migration.sync.tokenRequired'), life: 5000 })
    return
  }
  syncBusy.value = true
  try {
    const job = await migrationApi.syncNow({
      token: syncToken.value.trim() || undefined,
      spaces: parseSpaces(syncSpacesText.value),
      keyMap: parseKeyMap(syncKeyMapText.value),
    })
    syncToken.value = ''
    jobs.value = [job, ...jobs.value]
    await show(job)
    toast.add({ severity: 'success', summary: t('migration.sync.started'), life: 4000 })
  } catch (e) {
    fail(e)
  } finally {
    syncBusy.value = false
  }
}

async function saveConnection() {
  connSaving.value = true
  try {
    const c = await migrationApi.saveConnection({ url: connUrl.value.trim(), token: connToken.value.trim() || undefined })
    connHasToken.value = c.hasToken
    connToken.value = ''
    toast.add({ severity: 'success', summary: t('migration.connection.saved'), life: 3000 })
  } catch (e) {
    fail(e)
  } finally {
    connSaving.value = false
  }
}

function mergeUserMap(lines: string) {
  const current = parseKeyMap(userMapText.value) ?? {}
  const incoming = parseKeyMap(lines) ?? {}
  userMapText.value = Object.entries({ ...current, ...incoming })
    .map(([k, v]) => `${k}=${v}`)
    .join('\n')
  openCreateWizard(3)
  toast.add({ severity: 'info', summary: t('migration.report.applyAuthorMapDone'), life: 4000 })
}

function prefillFromReport(r: MigrationReport | null) {
  if (!r) return
  if (!spacesText.value.trim() && r.spaces.length) spacesText.value = r.spaces.map((s) => s.sourceKey).join(', ')
  const lines = keyMapSuggestionLines(r.spaces)
  if (lines.length) keyMapText.value = mergeKeyMapText(keyMapText.value, lines)
}

function mergeKeyMap(lines: string) {
  keyMapText.value = mergeKeyMapText(keyMapText.value, lines.split('\n').filter(Boolean))
  openCreateWizard(2)
  toast.add({ severity: 'info', summary: t('migration.report.applyKeyMapDone'), life: 4000 })
}

function openCreateWizard(step = 0) {
  wizardStep.value = step
  createOpen.value = true
  if (step === 0) prefillFromReport(report.value)
}

function wizardNext() {
  if (wizardStep.value < wizardItems.value.length - 1) wizardStep.value++
}

function wizardBack() {
  if (wizardStep.value > 0) wizardStep.value--
}

const fail = (e: unknown) => toast.add({ severity: 'error', summary: errorMessage(e, t, te), life: 6000 })
const severity = (s: MigrationStatus) =>
  s === 'Completed' ? 'success' : s === 'CompletedWithErrors' ? 'warn' : s === 'Failed' ? 'danger' : s === 'Running' || s === 'Queued' ? 'info' : 'secondary'
const percent = (j: MigrationJob) => (j.pagesTotal > 0 ? Math.min(100, Math.round(((j.pagesDone + j.pagesFailed) / j.pagesTotal) * 100)) : 0)
const when = (iso: string | null) => (iso ? formatDate(iso, locale.locale, { dateStyle: 'medium', timeStyle: 'short' }) : '—')

async function load() {
  try {
    jobs.value = await migrationApi.list()
    if (selected.value) {
      const fresh = jobs.value.find((j) => j.id === selected.value!.id)
      if (fresh) await show(fresh, false)
    }
  } catch (e) {
    fail(e)
  } finally {
    loading.value = false
  }
}

async function show(job: MigrationJob, resetDetail = true) {
  const finishedNow = selected.value && isActive(selected.value.status) && !isActive(job.status)
  selected.value = job
  if (finishedNow && job.mode === 'DeltaExecute' && job.status === 'Completed') {
    void loadConnection()
  }
  if (resetDetail) {
    report.value = null
    events.value = []
    restartToken.value = ''
  }
  // The report exists once the job ended; events keep coming while it runs.
  const wantsReport = job.hasReport && (resetDetail || finishedNow || !report.value)
  const [r, ev] = await Promise.all([
    wantsReport ? migrationApi.report(job.id).catch(() => null) : Promise.resolve(report.value),
    migrationApi.events(job.id).catch(() => events.value),
  ])
  report.value = r
  events.value = ev
  if (job.pagesFailed > 0 && (resetDetail || finishedNow || !failedPages.value.length)) {
    failedPages.value = await migrationApi.failedPages(job.id).catch(() => [])
  } else if (job.pagesFailed === 0) {
    failedPages.value = []
  }
}

function fillFormFromOptions(o: MigrationJobOptions) {
  spacesText.value = o.spaces?.join(', ') ?? ''
  keyMapText.value = o.keyMap ? Object.entries(o.keyMap).map(([k, v]) => `${k}=${v}`).join('\n') : ''
  userMapText.value = o.userMap ? Object.entries(o.userMap).map(([k, v]) => `${k}=${v}`).join('\n') : ''
  reconvert.value = o.reconvert
  mapUsersByEmail.value = o.mapUsersByEmail
  importJiraLinks.value = o.importJiraLinks
  jiraConnectorId.value = o.jiraConnectorId
  jiraProjectKeysText.value = o.jiraRemoteLinkProjectKeys?.join(', ') ?? ''
  spacePermissionsXmlPath.value = o.spacePermissionsXmlArchivePath ?? ''
  mode.value = selected.value?.mode === 'DryRun' ? 'dry' : 'import'
}

function openEdit() {
  if (!selected.value) return
  fillFormFromOptions(selected.value.options)
  void loadJiraConnectors()
  editOpen.value = true
}

async function saveEdit() {
  if (!selected.value) return
  busy.value = true
  try {
    const job = await migrationApi.update(selected.value.id, {
      spaces: parseSpaces(spacesText.value),
      keyMap: parseKeyMap(keyMapText.value),
      reconvert: reconvert.value,
      mapUsersByEmail: mapUsersByEmail.value,
      userMap: parseKeyMap(userMapText.value),
      jiraConnectorId: importJiraLinks.value && jiraConnectorId.value ? jiraConnectorId.value : null,
      importJiraLinks: importJiraLinks.value && !!jiraConnectorId.value,
      jiraRemoteLinkProjectKeys: importJiraLinks.value ? parseSpaces(jiraProjectKeysText.value) : null,
      spacePermissionsXmlArchivePath: spacePermissionsXmlPath.value.trim() || null,
    })
    editOpen.value = false
    jobs.value = jobs.value.map((j) => (j.id === job.id ? job : j))
    await show(job, false)
    toast.add({ severity: 'success', summary: t('migration.updated'), life: 3000 })
  } catch (e) {
    fail(e)
  } finally {
    busy.value = false
  }
}

function removeJob() {
  const job = selected.value
  if (!job || isActive(job.status)) return
  confirm.require({
    header: t('common.confirmTitle'),
    message: t('migration.confirmDelete'),
    acceptLabel: t('common.yes'),
    rejectLabel: t('common.no'),
    accept: async () => {
      busy.value = true
      try {
        await migrationApi.remove(job.id)
        selected.value = null
        report.value = null
        events.value = []
        failedPages.value = []
        jobs.value = jobs.value.filter((j) => j.id !== job.id)
        toast.add({ severity: 'success', summary: t('migration.deleted'), life: 3000 })
      } catch (e) {
        fail(e)
      } finally {
        busy.value = false
      }
    },
  })
}

async function loadJiraConnectors() {
  try {
    jiraConnectors.value = await jiraLinksApi.jiraConnectors()
  } catch {
    jiraConnectors.value = []
  }
}

watch(createOpen, (open) => {
  if (!open) return
  void loadJiraConnectors()
  if (!url.value.trim() && connUrl.value.trim()) url.value = connUrl.value.trim()
  if (!url.value.trim()) {
    try {
      url.value = sessionStorage.getItem(MIGRATION_URL_KEY) ?? ''
    } catch {
      /* private mode */
    }
  }
  if (wizardStep.value === 0) prefillFromReport(report.value)
})

async function create() {
  busy.value = true
  try {
    const trimmedUrl = url.value.trim()
    const job = await migrationApi.create({
      url: trimmedUrl,
      token: token.value,
      dryRun: mode.value === 'dry',
      spaces: parseSpaces(spacesText.value),
      keyMap: parseKeyMap(keyMapText.value),
      reconvert: reconvert.value,
      mapUsersByEmail: mapUsersByEmail.value,
      userMap: parseKeyMap(userMapText.value),
      jiraConnectorId: importJiraLinks.value && jiraConnectorId.value ? jiraConnectorId.value : null,
      importJiraLinks: importJiraLinks.value && !!jiraConnectorId.value,
      jiraRemoteLinkProjectKeys: importJiraLinks.value ? parseSpaces(jiraProjectKeysText.value) : null,
      spacePermissionsXmlArchivePath: spacePermissionsXmlPath.value.trim() || null,
    })
    try {
      sessionStorage.setItem(MIGRATION_URL_KEY, trimmedUrl)
    } catch {
      /* private mode */
    }
    createOpen.value = false
    token.value = ''
    jobs.value = [job, ...jobs.value]
    await show(job)
  } catch (e) {
    fail(e)
  } finally {
    busy.value = false
  }
}

async function run(fn: () => Promise<MigrationJob>) {
  busy.value = true
  try {
    const job = await fn()
    restartToken.value = ''
    jobs.value = jobs.value.map((j) => (j.id === job.id ? job : j))
    await show(job, false)
  } catch (e) {
    fail(e)
  } finally {
    busy.value = false
  }
}

const start = () => selected.value && run(() => migrationApi.start(selected.value!.id, restartToken.value || undefined))
const pause = () => selected.value && run(() => migrationApi.pause(selected.value!.id))

function cancel() {
  const job = selected.value
  if (!job) return
  confirm.require({
    header: t('common.confirmTitle'),
    message: t('migration.confirmCancel'),
    acceptLabel: t('common.yes'),
    rejectLabel: t('common.no'),
    accept: () => run(() => migrationApi.cancel(job.id)),
  })
}

const canStart = computed(() => !!selected.value && !isActive(selected.value.status) && (!needsToken(selected.value.status) || restartToken.value.length > 0))
const executed = computed(() => selected.value?.mode === 'Execute' || selected.value?.mode === 'DeltaExecute')

// Progress is polled while a job is active (the worker, not this page, does the work).
let timer: ReturnType<typeof setInterval> | null = null
onMounted(async () => {
  await Promise.all([load(), loadConnection()])
  timer = setInterval(() => {
    if (jobs.value.some((j) => isActive(j.status)) || (selected.value && isActive(selected.value.status))) void load()
  }, 3000)
})
onBeforeUnmount(() => {
  if (timer) clearInterval(timer)
})
</script>

<template>
  <section class="page" data-testid="confluence-migration">
    <header class="page-head">
      <h1>{{ t('migration.title') }}</h1>
      <Button icon="pi pi-plus" :label="t('migration.new')" data-testid="new-migration" @click="openCreateWizard(0)" />
    </header>
    <Message severity="info" :closable="false">{{ t('migration.intro') }}</Message>

    <section class="connection" data-testid="confluence-connection" :aria-label="t('migration.connection.title')">
      <h2>{{ t('migration.connection.title') }}</h2>
      <p class="muted">{{ t('migration.connection.intro') }}</p>
      <form class="conn-form" @submit.prevent="saveConnection">
        <label for="conn-url">{{ t('migration.connection.url') }}</label>
        <InputText id="conn-url" v-model="connUrl" dir="ltr" class="wide" required data-testid="conn-url" />
        <label for="conn-token">{{ t('migration.connection.token') }}</label>
        <Password id="conn-token" v-model="connToken" input-id="conn-token" class="wide" :feedback="false" toggle-mask autocomplete="off" :placeholder="connHasToken ? t('migration.connection.tokenKeep') : undefined" data-testid="conn-token" />
        <p v-if="connHasToken" class="muted small">{{ t('migration.connection.hasToken') }}</p>
        <Button type="submit" icon="pi pi-save" :label="t('common.save')" :loading="connSaving" data-testid="conn-save" />
      </form>

      <section class="sync" data-testid="confluence-sync">
        <h3>{{ t('migration.sync.title') }}</h3>
        <p class="muted">{{ t('migration.sync.intro') }}</p>
        <p class="muted small">
          <a class="sync-doc-link" :href="`${TECHNICAL_HELP_PATH}#confluence`" target="_blank" rel="noopener">{{ t('migration.sync.technicalGuide') }}</a>
        </p>
        <p v-if="connLastDeltaSync" class="muted small">{{ t('migration.sync.lastAt', { time: when(connLastDeltaSync) }) }}</p>
        <p v-else class="muted small">{{ t('migration.sync.never') }}</p>
        <label for="sync-spaces">{{ t('migration.spaces') }}</label>
        <InputText id="sync-spaces" v-model="syncSpacesText" dir="ltr" class="wide" placeholder="ENG, OPS" data-testid="sync-spaces" />
        <small class="muted">{{ t('migration.sync.spacesHelp') }}</small>
        <label for="sync-keys">{{ t('migration.keyMap') }}</label>
        <Textarea id="sync-keys" v-model="syncKeyMapText" dir="ltr" rows="3" class="wide" auto-resize data-testid="sync-keymap" />
        <div class="sync-actions">
          <Button type="button" icon="pi pi-save" severity="secondary" :label="t('migration.sync.saveSettings')" :loading="syncBusy" :disabled="!connHasToken" data-testid="sync-save-settings" @click="saveSyncSettings" />
          <Button type="button" icon="pi pi-refresh" :label="t('migration.sync.now')" :loading="syncBusy" :disabled="!connUrl.trim()" data-testid="sync-now" @click="syncNow" />
        </div>
        <template v-if="!connHasToken">
          <label for="sync-token">{{ t('migration.sync.token') }}</label>
          <Password id="sync-token" v-model="syncToken" class="wide" :feedback="false" toggle-mask autocomplete="off" data-testid="sync-token" />
        </template>
      </section>
    </section>

    <DataTable :value="jobs" :loading="loading" data-key="id" size="small" striped-rows selection-mode="single" @row-click="(e) => show(e.data)">
      <template #empty>{{ t('migration.empty') }}</template>
      <Column :header="t('migration.source')">
        <template #body="{ data }"><span dir="ltr">{{ data.sourceUrl }}</span></template>
      </Column>
      <Column :header="t('migration.mode')">
        <template #body="{ data }">{{ modeLabel(data.mode) }}</template>
      </Column>
      <Column :header="t('migration.status')">
        <template #body="{ data }"><Tag :severity="severity(data.status)" :value="t(`migration.statuses.${data.status}`)" /></template>
      </Column>
      <Column :header="t('migration.progress')">
        <template #body="{ data }">{{ data.pagesDone }} / {{ data.pagesTotal }}</template>
      </Column>
      <Column :header="t('migration.created')">
        <template #body="{ data }">{{ when(data.createdAt) }}</template>
      </Column>
    </DataTable>

    <article v-if="selected" class="detail" :aria-label="t('migration.details')" data-testid="migration-detail">
      <header class="detail-head">
        <h2>
          <span dir="ltr">{{ selected.sourceUrl }}</span>
          <Tag :severity="severity(selected.status)" :value="t(`migration.statuses.${selected.status}`)" data-testid="job-status" />
        </h2>
        <div class="actions">
          <Button v-if="!isActive(selected.status)" icon="pi pi-pencil" severity="secondary" :label="t('migration.editJob')" :disabled="busy" data-testid="edit-migration" @click="openEdit" />
          <Button v-if="!isActive(selected.status)" icon="pi pi-trash" severity="danger" text :label="t('migration.deleteJob')" :disabled="busy" data-testid="delete-migration" @click="removeJob" />
          <Button v-if="isActive(selected.status)" icon="pi pi-pause" severity="secondary" :label="t('migration.pause')" :disabled="busy || selected.control === 'Pause'" data-testid="pause" @click="pause" />
          <Button v-if="['Created', 'Queued', 'Running', 'Paused'].includes(selected.status)" icon="pi pi-times" severity="danger" text :label="t('migration.cancel')" :disabled="busy || selected.control === 'Cancel'" data-testid="cancel" @click="cancel" />
        </div>
      </header>

      <p class="muted">
        {{ t('migration.sourceVersion', { v: selected.sourceVersion ?? '—' }) }} ·
        {{ modeLabel(selected.mode) }} ·
        {{ t('migration.startedAt', { time: when(selected.startedAt) }) }}
      </p>

      <ProgressBar :value="percent(selected)" :show-value="true" :aria-label="t('migration.progress')" data-testid="job-progress" />
      <p class="counters" data-testid="job-counters">
        {{ t('migration.counters', { spaces: `${selected.spacesDone}/${selected.spacesTotal}`, pages: `${selected.pagesDone}/${selected.pagesTotal}`, versions: selected.versionsDone, failed: selected.pagesFailed, warnings: selected.warnings }) }}
      </p>
      <p v-if="selected.currentOperation" class="muted" dir="auto" aria-live="polite">{{ selected.currentOperation }}</p>
      <Message v-if="selected.control" severity="warn" :closable="false">{{ t(selected.control === 'Pause' ? 'migration.pauseRequested' : 'migration.cancelRequested') }}</Message>

      <form v-if="!isActive(selected.status)" class="start" @submit.prevent="start">
        <template v-if="needsToken(selected.status)">
          <label for="restart-token">{{ t('migration.tokenAgain') }}</label>
          <Password id="restart-token" v-model="restartToken" input-id="restart-token-input" :feedback="false" toggle-mask :input-props="{ autocomplete: 'off' }" fluid />
        </template>
        <Button
          type="submit"
          icon="pi pi-play"
          :label="t(selected.status === 'Created' ? 'migration.start' : selected.status === 'Paused' ? 'migration.resume' : 'migration.runAgain')"
          :disabled="busy || !canStart"
          data-testid="start"
        />
      </form>

      <MigrationReportPanel :report="report" :events="events" :executed="executed" :failed-pages="failedPages" @apply-author-map="mergeUserMap" @apply-key-map="mergeKeyMap" />
    </article>

    <Dialog v-model:visible="createOpen" modal :header="t('migration.new')" :style="{ inlineSize: 'min(36rem, 95vw)' }" data-testid="migration-wizard">
      <Steps :model="wizardItems" :active-step="wizardStep" readonly class="wizard-steps" />
      <form class="form" autocomplete="off" @submit.prevent="wizardStep < wizardItems.length - 1 ? wizardNext() : create()">
        <template v-if="wizardStep === 0">
          <p class="muted">{{ t('migration.wizard.sourceHelp') }}</p>
          <label for="m-url">{{ t('migration.url') }}</label>
          <InputText id="m-url" v-model="url" dir="ltr" placeholder="https://wiki.example.com" required data-testid="m-url" />
          <small class="muted">{{ t('migration.urlHelp') }}</small>
          <label for="m-token">{{ t('migration.token') }}</label>
          <Password id="m-token" v-model="token" input-id="m-token-input" :feedback="false" toggle-mask :input-props="{ autocomplete: 'off' }" fluid required data-testid="m-token" />
          <small class="muted">{{ t('migration.tokenHelp') }}</small>
        </template>

        <template v-else-if="wizardStep === 1">
          <fieldset>
            <legend>{{ t('migration.mode') }}</legend>
            <div class="radio"><RadioButton v-model="mode" input-id="mode-dry" value="dry" /><label for="mode-dry">{{ t('migration.modeDryHelp') }}</label></div>
            <div class="radio"><RadioButton v-model="mode" input-id="mode-import" value="import" /><label for="mode-import">{{ t('migration.modeImportHelp') }}</label></div>
          </fieldset>
        </template>

        <template v-else-if="wizardStep === 2">
          <label for="m-spaces">{{ t('migration.spaces') }}</label>
          <InputText id="m-spaces" v-model="spacesText" dir="ltr" placeholder="ENG, OPS" data-testid="m-spaces" />
          <small class="muted">{{ t('migration.spacesHelp') }}</small>
          <label for="m-keys">{{ t('migration.keyMap') }}</label>
          <Textarea id="m-keys" v-model="keyMapText" dir="ltr" rows="4" placeholder="docs=DOCS" auto-resize data-testid="m-keys" />
          <small class="muted">{{ t('migration.keyMapHelp') }}</small>
          <p v-if="report && keyMapSuggestionLines(report.spaces).length" class="muted small">{{ t('migration.wizard.keyMapFromReport') }}</p>
        </template>

        <template v-else-if="wizardStep === 3">
          <fieldset>
            <legend>{{ t('migration.people') }}</legend>
            <div class="radio"><Checkbox v-model="mapUsersByEmail" binary input-id="m-map-email" data-testid="m-map-email" /><label for="m-map-email">{{ t('migration.mapByEmail') }}</label></div>
            <small class="muted">{{ t('migration.mapByEmailHelp') }}</small>
            <label for="m-usermap">{{ t('migration.userMap') }}</label>
            <Textarea id="m-usermap" v-model="userMapText" dir="ltr" rows="4" placeholder="vali=vali@example.com" auto-resize />
            <small class="muted">{{ t('migration.userMapHelp') }}</small>
          </fieldset>
        </template>

        <template v-else>
          <div class="radio"><Checkbox v-model="reconvert" binary input-id="m-reconvert" /><label for="m-reconvert">{{ t('migration.reconvert') }}</label></div>
          <small class="muted">{{ t('migration.reconvertHelp') }}</small>
          <fieldset v-if="mode === 'import'" class="jira-import" data-testid="m-jira-import">
            <legend>{{ t('migration.jiraLinks.title') }}</legend>
            <div class="radio"><Checkbox v-model="importJiraLinks" binary input-id="m-jira-links" data-testid="m-jira-links" /><label for="m-jira-links">{{ t('migration.jiraLinks.enable') }}</label></div>
            <template v-if="importJiraLinks">
              <Select id="m-jira-conn" v-model="jiraConnectorId" :options="jiraConnectors" option-label="name" option-value="id" class="wide" data-testid="m-jira-connector" />
              <InputText id="m-jira-projects" v-model="jiraProjectKeysText" dir="ltr" placeholder="PROJ, ENG" data-testid="m-jira-projects" />
            </template>
          </fieldset>
          <label for="m-xml-perms">{{ t('migration.spacePermissionsXml') }}</label>
          <InputText id="m-xml-perms" v-model="spacePermissionsXmlPath" dir="ltr" placeholder="D:\backup\confluence-export.zip" data-testid="m-xml-perms" />
          <small class="muted">{{ t('migration.spacePermissionsXmlHelp') }}</small>
          <p class="review muted">{{ t('migration.wizard.review') }}</p>
        </template>

        <div class="wizard-nav">
          <Button v-if="wizardStep > 0" type="button" text :label="t('migration.wizard.back')" data-testid="m-wizard-back" @click="wizardBack" />
          <Button
            v-if="wizardStep < wizardItems.length - 1"
            type="submit"
            icon="pi pi-arrow-right"
            icon-pos="right"
            :label="t('migration.wizard.next')"
            :disabled="!canWizardNext"
            data-testid="m-wizard-next"
          />
          <Button v-else type="submit" :label="t('migration.create')" :loading="busy" :disabled="!url || !token" data-testid="m-create" />
        </div>
      </form>
    </Dialog>

    <Dialog v-model:visible="editOpen" modal :header="t('migration.editJob')" :style="{ inlineSize: 'min(36rem, 95vw)' }">
      <form class="form" @submit.prevent="saveEdit">
        <label for="e-spaces">{{ t('migration.spaces') }}</label>
        <InputText id="e-spaces" v-model="spacesText" dir="ltr" placeholder="ENG, OPS" />
        <label for="e-keys">{{ t('migration.keyMap') }}</label>
        <Textarea id="e-keys" v-model="keyMapText" dir="ltr" rows="3" auto-resize />
        <div class="radio"><Checkbox v-model="reconvert" binary input-id="e-reconvert" /><label for="e-reconvert">{{ t('migration.reconvert') }}</label></div>
        <fieldset v-if="mode === 'import'" class="jira-import">
          <legend>{{ t('migration.jiraLinks.title') }}</legend>
          <div class="radio"><Checkbox v-model="importJiraLinks" binary input-id="e-jira-links" /><label for="e-jira-links">{{ t('migration.jiraLinks.enable') }}</label></div>
          <template v-if="importJiraLinks">
            <Select id="e-jira-conn" v-model="jiraConnectorId" :options="jiraConnectors" option-label="name" option-value="id" class="wide" />
            <InputText id="e-jira-projects" v-model="jiraProjectKeysText" dir="ltr" placeholder="PROJ, ENG" />
          </template>
        </fieldset>
        <label for="e-xml-perms">{{ t('migration.spacePermissionsXml') }}</label>
        <InputText id="e-xml-perms" v-model="spacePermissionsXmlPath" dir="ltr" />
        <small class="muted">{{ t('migration.spacePermissionsXmlHelp') }}</small>
        <Button type="submit" :label="t('common.save')" :loading="busy" data-testid="m-save-edit" />
      </form>
    </Dialog>
  </section>
</template>

<style scoped>
.page { display: grid; gap: var(--raavi-space-3); max-inline-size: 70rem; }
.page-head { display: flex; justify-content: space-between; align-items: center; gap: var(--raavi-space-3); flex-wrap: wrap; }
h1 { margin: 0; font-size: 1.6rem; }
.detail { display: grid; gap: var(--raavi-space-3); border: 1px solid var(--raavi-border); border-radius: var(--raavi-radius-sm); padding: var(--raavi-space-4); }
.detail-head { display: flex; justify-content: space-between; align-items: flex-start; gap: var(--raavi-space-3); flex-wrap: wrap; }
.detail-head h2 { margin: 0; font-size: 1.1rem; display: flex; gap: var(--raavi-space-2); align-items: center; flex-wrap: wrap; overflow-wrap: anywhere; }
.actions { display: flex; gap: var(--raavi-space-2); }
.start { display: grid; gap: var(--raavi-space-2); max-inline-size: 24rem; }
.form { display: grid; gap: var(--raavi-space-2); }
fieldset { border: 1px solid var(--raavi-border); border-radius: var(--raavi-radius-sm); display: grid; gap: var(--raavi-space-2); }
.radio { display: flex; gap: var(--raavi-space-2); align-items: flex-start; }
.muted { color: var(--raavi-text-muted); margin: 0; }
.small { font-size: 0.9em; }
.counters { margin: 0; }
.connection { display: grid; gap: var(--raavi-space-2); border: 1px solid var(--raavi-border); border-radius: var(--raavi-radius-sm); padding: var(--raavi-space-4); }
.connection h2 { margin: 0; font-size: 1.05rem; }
.conn-form { display: grid; gap: var(--raavi-space-2); max-inline-size: 28rem; }
.sync { display: grid; gap: var(--raavi-space-2); margin-block-start: var(--raavi-space-3); padding-block-start: var(--raavi-space-3); border-block-start: 1px solid var(--raavi-border); max-inline-size: 28rem; }
.sync h3 { margin: 0; font-size: 1rem; }
.sync-actions { display: flex; gap: var(--raavi-space-2); flex-wrap: wrap; }
.sync-doc-link { color: var(--raavi-link); }
.wide { inline-size: 100%; }
.wizard-steps { margin-block-end: var(--raavi-space-3); }
.wizard-nav { display: flex; gap: var(--raavi-space-2); flex-wrap: wrap; justify-content: flex-end; margin-block-start: var(--raavi-space-2); }
.review { font-size: 0.9rem; }
</style>
