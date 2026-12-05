<script setup lang="ts">
import { computed, onMounted, ref, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import { RouterLink } from 'vue-router'
import Button from 'primevue/button'
import Tag from 'primevue/tag'
import Message from 'primevue/message'
import { wikiApi } from '@/core/api/wiki'
import { tasksApi, type Task } from '@/core/api/tasks'
import { formatDate } from '@/core/i18n/locales'
import { useLocaleStore } from '@/stores/locale'
import PageQuickTaskDialog from './PageQuickTaskDialog.vue'
import AiHandoffDialog from '@/modules/handoff/components/AiHandoffDialog.vue'
import { taskToHandoffText } from '@/modules/handoff/services/contentPrep'

const props = defineProps<{
  contentId: string
  spaceKey: string
  pageId?: string | null
  pageTitle?: string | null
  presetTitle?: string | null
  presetNotes?: string | null
  selection?: string | null
}>()

const { t } = useI18n()
const locale = useLocaleStore()
const tasks = ref<Task[]>([])
const loading = ref(false)
const error = ref<string | null>(null)
const createOpen = ref(false)
const canCreate = ref(false)
const handoffOpen = ref(false)
const handoffBody = ref('')
const handoffTitle = ref('')

function openHandoff(task: Task) {
  handoffBody.value = taskToHandoffText(task)
  handoffTitle.value = task.title
  handoffOpen.value = true
}

const presetTitle = computed(() => props.presetTitle)
const presetNotes = computed(() => props.presetNotes)

async function load() {
  loading.value = true
  error.value = null
  try {
    tasks.value = await tasksApi.forContent(props.contentId)
  } catch (e) {
    error.value = e instanceof Error ? e.message : String(e)
    tasks.value = []
  } finally {
    loading.value = false
  }
}

function openCreate() {
  createOpen.value = true
}

async function loadSpaceRights() {
  try {
    canCreate.value = (await wikiApi.space(props.spaceKey)).value.rights.canCreate
  } catch {
    canCreate.value = false
  }
}

watch(() => props.contentId, load)
watch(() => props.spaceKey, loadSpaceRights)
onMounted(() => {
  void loadSpaceRights()
  void load()
})

defineExpose({ openCreate, reload: load })
</script>

<template>
  <section class="page-tasks" :aria-label="t('tasks.pagePanel.title')" data-testid="page-related-tasks">
    <header>
      <h2>{{ t('tasks.pagePanel.title') }}</h2>
      <div class="actions">
        <Button
          v-if="canCreate"
          size="small"
          icon="pi pi-plus"
          :label="t('tasks.pagePanel.create')"
          data-testid="page-task-create"
          @click="openCreate"
        />
        <Button
          as="router-link"
          :to="{ name: 'space-tasks', params: { key: spaceKey } }"
          size="small"
          text
          icon="pi pi-list"
          :label="t('tasks.pagePanel.viewAll')"
        />
      </div>
    </header>
    <Message v-if="error" severity="error" :closable="false">{{ error }}</Message>
    <p v-if="loading" class="muted">{{ t('tasks.pagePanel.loading') }}</p>
    <p v-else-if="tasks.length === 0" class="muted">{{ t('tasks.pagePanel.empty') }}</p>
    <ul v-else class="list">
      <li v-for="task in tasks" :key="task.id" class="row">
        <div class="main">
          <RouterLink :to="{ name: 'space-tasks', params: { key: spaceKey }, query: { task: task.id } }" class="title-link">
            {{ task.title }}
          </RouterLink>
          <Button
            text
            rounded
            size="small"
            icon="pi pi-external-link"
            :aria-label="t('handoff.taskAria')"
            data-testid="page-task-handoff"
            @click="openHandoff(task)"
          />
          <Tag
            v-if="task.workflowStatus"
            :value="task.workflowStatus.name"
            :style="task.workflowStatus.color ? { background: task.workflowStatus.color } : undefined"
          />
          <Tag v-else :severity="task.status === 'Done' ? 'success' : 'info'" :value="t(`tasks.filter${task.status}`)" />
          <span v-if="task.dueDate" class="muted due">{{ formatDate(task.dueDate, locale.locale, { dateStyle: 'medium' }) }}</span>
          <span v-if="task.assigneeName" class="muted">{{ task.assigneeName }}</span>
        </div>
      </li>
    </ul>

    <PageQuickTaskDialog
      v-model:visible="createOpen"
      :space-key="spaceKey"
      :content-id="contentId"
      :page-id="pageId ?? contentId"
      :selection="selection"
      :preset-title="presetTitle"
      :preset-notes="presetNotes"
      @created="load"
    />

    <AiHandoffDialog
      v-model:visible="handoffOpen"
      :modes="['custom']"
      :page-id="contentId"
      :space-key="spaceKey"
      :content-title="pageTitle ? t('handoff.taskOnPage', { title: handoffTitle, page: pageTitle }) : t('handoff.taskSource', { title: handoffTitle })"
      :get-content="() => handoffBody"
    />
  </section>
</template>

<style scoped>
.page-tasks { display: grid; gap: var(--raavi-space-2); border-block-start: 1px solid var(--raavi-border); padding-block-start: var(--raavi-space-3); }
header { display: flex; flex-wrap: wrap; justify-content: space-between; gap: var(--raavi-space-2); align-items: center; }
h2 { margin: 0; font-size: 1rem; }
.actions { display: flex; gap: var(--raavi-space-2); flex-wrap: wrap; }
.list { list-style: none; margin: 0; padding: 0; display: grid; gap: var(--raavi-space-2); }
.row { display: flex; flex-wrap: wrap; gap: var(--raavi-space-2); align-items: center; }
.main { display: flex; flex-wrap: wrap; gap: var(--raavi-space-2); align-items: center; }
.title-link { font-weight: 600; }
.muted { color: var(--raavi-text-muted); font-size: 0.9rem; }
</style>