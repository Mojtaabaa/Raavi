<script setup lang="ts">
import { onMounted, ref, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import Button from 'primevue/button'
import Dialog from 'primevue/dialog'
import InputText from 'primevue/inputtext'
import Select from 'primevue/select'
import Textarea from 'primevue/textarea'
import Tag from 'primevue/tag'
import JiraCreateExtraFields from '@/modules/integrations/JiraCreateExtraFields.vue'
import { jiraExtraFieldsPayload, jiraLinksApi, taskJiraLinksApi, type TaskJiraLink } from '@/core/api/integrations'
import { errorMessage } from '@/core/api/errors'
import { useToast } from 'primevue/usetoast'

const props = defineProps<{ taskId: string; canEdit: boolean; defaultSummary?: string | null }>()

const { t, te } = useI18n()
const toast = useToast()
const links = ref<TaskJiraLink[]>([])
const loading = ref(false)
const createOpen = ref(false)
const linkOpen = ref(false)
const connectors = ref<{ id: string; name: string }[]>([])
const projects = ref<{ id: string; key: string; name: string }[]>([])
const types = ref<{ id: string; name: string; subtask?: boolean }[]>([])
const connectorId = ref<string | null>(null)
const projectKey = ref<string | null>(null)
const issueTypeId = ref<string | null>(null)
const summary = ref('')
const description = ref('')
const searchQ = ref('')
const searchHits = ref<{ id: string; key: string; summary: string; status: string; url: string }[]>([])
const busy = ref(false)
const extraFields = ref<Record<string, unknown>>({})

function syncLabel(state: string) {
  const key = `jiraLinks.sync.${state}`
  return te(key) ? t(key) : state
}

function syncSeverity(state: string): 'success' | 'warn' | 'danger' | 'secondary' {
  if (state === 'Synced') return 'success'
  if (state === 'PendingRemoteLink') return 'warn'
  if (state === 'RemoteLinkFailed' || state === 'IssueUnavailable') return 'danger'
  return 'secondary'
}

async function load() {
  loading.value = true
  try {
    links.value = await taskJiraLinksApi.list(props.taskId)
  } catch (e) {
    toast.add({ severity: 'error', summary: errorMessage(e, t, te), life: 5000 })
    links.value = []
  } finally {
    loading.value = false
  }
}

watch(() => props.taskId, load)
onMounted(load)

async function openCreate() {
  createOpen.value = true
  summary.value = props.defaultSummary?.slice(0, 255) ?? ''
  description.value = ''
  connectors.value = await jiraLinksApi.jiraConnectors()
  connectorId.value = connectors.value[0]?.id ?? null
  if (connectorId.value) await loadProjects()
}

async function loadProjects() {
  if (!connectorId.value) return
  projects.value = await jiraLinksApi.projects(connectorId.value)
  projectKey.value = projects.value[0]?.key ?? null
  if (projectKey.value) await loadTypes()
}

async function loadTypes() {
  if (!connectorId.value || !projectKey.value) return
  types.value = await jiraLinksApi.issueTypes(connectorId.value, projectKey.value)
  issueTypeId.value = types.value.find((x) => !x.subtask)?.id ?? types.value[0]?.id ?? null
  extraFields.value = {}
}

async function submitCreate() {
  if (!connectorId.value || !projectKey.value || !issueTypeId.value || !summary.value.trim()) return
  busy.value = true
  try {
    await taskJiraLinksApi.create(props.taskId, {
      connectorId: connectorId.value,
      projectKey: projectKey.value,
      issueTypeId: issueTypeId.value,
      summary: summary.value.trim(),
      description: description.value || undefined,
      extraFields: jiraExtraFieldsPayload(extraFields.value),
    })
    createOpen.value = false
    await load()
    toast.add({ severity: 'success', summary: t('jiraLinks.linkExisting'), life: 2500 })
  } catch (e) {
    toast.add({ severity: 'error', summary: errorMessage(e, t, te), life: 6000 })
  } finally {
    busy.value = false
  }
}

async function openLink() {
  linkOpen.value = true
  searchQ.value = ''
  searchHits.value = []
  connectors.value = await jiraLinksApi.jiraConnectors()
  connectorId.value = connectors.value[0]?.id ?? null
}

async function runSearch() {
  if (!connectorId.value || !searchQ.value.trim()) return
  searchHits.value = await jiraLinksApi.search(connectorId.value, searchQ.value.trim())
}

async function pickHit(key: string) {
  if (!connectorId.value) return
  busy.value = true
  try {
    await taskJiraLinksApi.link(props.taskId, { connectorId: connectorId.value, issueKeyOrId: key })
    linkOpen.value = false
    await load()
  } catch (e) {
    toast.add({ severity: 'error', summary: errorMessage(e, t, te), life: 6000 })
  } finally {
    busy.value = false
  }
}

async function refresh(link: TaskJiraLink) {
  await taskJiraLinksApi.refresh(props.taskId, link.id)
  await load()
}

async function unlink(link: TaskJiraLink) {
  if (!confirm(t('jiraLinks.confirmUnlink', { key: link.issueKey }))) return
  await taskJiraLinksApi.unlink(props.taskId, link.id)
  await load()
}
</script>

<template>
  <section class="jira-links" data-testid="task-jira-links">
    <h3>{{ t('jiraLinks.taskTitle') }}</h3>
    <p v-if="loading" class="muted">{{ t('common.loading') }}</p>
    <ul v-else-if="links.length" class="list">
      <li v-for="link in links" :key="link.id" class="row">
        <a v-if="link.issueUrl" :href="link.issueUrl" target="_blank" rel="noopener" dir="ltr">{{ link.issueKey }}</a>
        <span v-else dir="ltr">{{ link.issueKey }}</span>
        <span dir="auto" class="grow">{{ link.summary }}</span>
        <Tag v-if="link.status" :value="link.status" severity="secondary" />
        <Tag v-if="link.syncState !== 'Synced'" :severity="syncSeverity(link.syncState)" :value="syncLabel(link.syncState)" />
        <Button text size="small" icon="pi pi-refresh" :aria-label="t('jiraLinks.refresh')" @click="refresh(link)" />
        <Button v-if="canEdit" text size="small" severity="danger" icon="pi pi-times" :aria-label="t('jiraLinks.unlink')" @click="unlink(link)" />
      </li>
    </ul>
    <p v-else class="muted">{{ t('jiraLinks.taskEmpty') }}</p>
    <div v-if="canEdit" class="actions">
      <Button type="button" size="small" :label="t('jiraLinks.create')" data-testid="task-jira-create" @click="openCreate" />
      <Button type="button" size="small" outlined :label="t('jiraLinks.linkExisting')" data-testid="task-jira-link" @click="openLink" />
    </div>
  </section>

  <Dialog v-model:visible="createOpen" modal :header="t('jiraLinks.create')" :style="{ inlineSize: 'min(32rem, 95vw)' }">
    <form class="form" @submit.prevent="submitCreate">
      <Select v-model="connectorId" :options="connectors" option-label="name" option-value="id" :placeholder="t('jiraLinks.connector')" @update:model-value="loadProjects" />
      <Select v-model="projectKey" :options="projects" option-label="name" option-value="key" :placeholder="t('jiraLinks.project')" @update:model-value="loadTypes" />
      <Select v-model="issueTypeId" :options="types" option-label="name" option-value="id" :placeholder="t('jiraLinks.issueType')" />
      <InputText v-model="summary" :placeholder="t('jiraLinks.summary')" maxlength="255" required />
      <Textarea v-model="description" rows="3" :placeholder="t('jiraLinks.description')" auto-resize />
      <JiraCreateExtraFields
        v-model:values="extraFields"
        :connector-id="connectorId"
        :project-key="projectKey"
        :issue-type-id="issueTypeId"
      />
      <Button type="submit" :loading="busy" :disabled="!summary.trim()" :label="t('jiraLinks.create')" />
    </form>
  </Dialog>

  <Dialog v-model:visible="linkOpen" modal :header="t('jiraLinks.linkExisting')" :style="{ inlineSize: 'min(32rem, 95vw)' }">
    <div class="form">
      <Select v-model="connectorId" :options="connectors" option-label="name" option-value="id" />
      <div class="row">
        <InputText v-model="searchQ" :placeholder="t('jiraLinks.searchHint')" @keydown.enter.prevent="runSearch" />
        <Button type="button" :label="t('common.search')" @click="runSearch" />
      </div>
      <ul v-if="searchHits.length" class="hits">
        <li v-for="hit in searchHits" :key="hit.id">
          <button type="button" class="hit" @click="pickHit(hit.key)">
            <strong dir="ltr">{{ hit.key }}</strong> — <span dir="auto">{{ hit.summary }}</span>
          </button>
        </li>
      </ul>
    </div>
  </Dialog>
</template>

<style scoped>
.jira-links { display: grid; gap: var(--raavi-space-2); }
h3 { margin: 0; font-size: 1rem; }
.list { list-style: none; margin: 0; padding: 0; display: grid; gap: var(--raavi-space-1); }
.row { display: flex; flex-wrap: wrap; gap: var(--raavi-space-2); align-items: center; }
.grow { flex: 1 1 8rem; }
.muted { color: var(--raavi-text-muted); }
.actions { display: flex; flex-wrap: wrap; gap: var(--raavi-space-2); }
.form { display: grid; gap: var(--raavi-space-2); }
.hits { list-style: none; margin: 0; padding: 0; display: grid; gap: var(--raavi-space-1); }
.hit { text-align: start; width: 100%; padding: var(--raavi-space-2); border: 1px solid var(--raavi-border); border-radius: var(--raavi-radius-sm); background: var(--raavi-surface); cursor: pointer; }
</style>