<script setup lang="ts">
import { onMounted, ref, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import { useToast } from 'primevue/usetoast'
import Button from 'primevue/button'
import Tag from 'primevue/tag'
import Textarea from 'primevue/textarea'
import {
  aiApi,
  type TaskAiAssigneeCandidate,
  type TaskAiDraft,
  type TaskAiRisk,
} from '@/core/api/ai'
import { tasksApi, type TaskPriority } from '@/core/api/tasks'
import { errorMessage } from '@/core/api/errors'

const props = defineProps<{
  spaceKey: string | null
  taskId?: string | null
  canCreate?: boolean
}>()

const emit = defineEmits<{ taskCreated: [] }>()

const { t, te } = useI18n()
const toast = useToast()

const available = ref(false)
const open = ref(false)
const busy = ref(false)
const risks = ref<TaskAiRisk[]>([])
const draftPrompt = ref('')
const draft = ref<TaskAiDraft | null>(null)
const assistQuestion = ref('')
const assistAnswer = ref('')
const recommendations = ref<TaskAiAssigneeCandidate[]>([])

onMounted(async () => {
  try {
    available.value = (await aiApi.status()).available
  } catch {
    available.value = false
  }
})

watch(
  () => [props.spaceKey, open.value] as const,
  ([key, isOpen]) => {
    if (isOpen && key) void loadRisks()
  },
)

watch(
  () => [props.taskId, open.value] as const,
  ([id, isOpen]) => {
    if (isOpen && id) void loadRecommendations()
    else recommendations.value = []
  },
)

async function loadRisks() {
  if (!props.spaceKey) return
  try {
    risks.value = await aiApi.taskRisks(props.spaceKey)
  } catch {
    risks.value = []
  }
}

async function loadRecommendations() {
  if (!props.taskId) return
  busy.value = true
  try {
    recommendations.value = await aiApi.taskRecommendAssignees(props.taskId)
  } catch (e) {
    recommendations.value = []
    toast.add({ severity: 'error', summary: errorMessage(e, t, te), life: 5000 })
  } finally {
    busy.value = false
  }
}

async function runDraft() {
  const prompt = draftPrompt.value.trim()
  if (!prompt) return
  busy.value = true
  draft.value = null
  try {
    const res = await aiApi.taskDraft({ spaceKey: props.spaceKey, prompt })
    draft.value = res.draft
  } catch (e) {
    toast.add({ severity: 'error', summary: errorMessage(e, t, te), life: 6000 })
  } finally {
    busy.value = false
  }
}

async function createFromDraft() {
  if (!draft.value || !props.spaceKey || !props.canCreate) return
  busy.value = true
  try {
    const p = draft.value.priority as TaskPriority
    await tasksApi.create(props.spaceKey, {
      title: draft.value.title,
      notes: draft.value.notes,
      dueDate: draft.value.dueDate,
      assigneeId: null,
      contentId: draft.value.contentId,
      priority: ['Lowest', 'Low', 'Normal', 'High', 'Highest'].includes(p) ? p : 'Normal',
      assignees: [],
    })
    draft.value = null
    draftPrompt.value = ''
    emit('taskCreated')
    await loadRisks()
    toast.add({ severity: 'success', summary: t('tasks.ai.created'), life: 2500 })
  } catch (e) {
    toast.add({ severity: 'error', summary: errorMessage(e, t, te), life: 6000 })
  } finally {
    busy.value = false
  }
}

async function runAssist() {
  const q = assistQuestion.value.trim()
  if (!q) return
  busy.value = true
  assistAnswer.value = ''
  try {
    const res = await aiApi.taskAssist({ question: q, spaceKey: props.spaceKey })
    assistAnswer.value = res.text
  } catch (e) {
    toast.add({ severity: 'error', summary: errorMessage(e, t, te), life: 6000 })
  } finally {
    busy.value = false
  }
}

function riskLabel(code: string) {
  const k = `tasks.ai.risk.${code}`
  return te(k) ? t(k) : code
}
</script>

<template>
  <section v-if="spaceKey" class="task-ai" data-testid="task-ai-panel">
    <Button
      size="small"
      severity="secondary"
      outlined
      icon="pi pi-sparkles"
      :label="t('tasks.ai.title')"
      :aria-expanded="open"
      data-testid="task-ai-toggle"
      @click="open = !open"
    />
    <div v-if="open" class="panel">
      <div class="block">
        <div class="row-head">
          <h3>{{ t('tasks.ai.risksTitle') }}</h3>
          <Button size="small" text icon="pi pi-refresh" :aria-label="t('tasks.ai.refresh')" data-testid="task-ai-risks-refresh" @click="loadRisks" />
        </div>
        <ul v-if="risks.length" class="risks">
          <li v-for="r in risks" :key="`${r.taskId}-${r.code}`" data-testid="task-ai-risk">
            <Tag :severity="r.code === 'sla_breached' ? 'danger' : 'warn'" :value="riskLabel(r.code)" />
            <span dir="auto">{{ r.title }}</span>
            <span class="muted">{{ r.detail }}</span>
          </li>
        </ul>
        <p v-else class="muted">{{ t('tasks.ai.risksEmpty') }}</p>
      </div>

      <template v-if="available">
        <div v-if="canCreate" class="block">
          <h3>{{ t('tasks.ai.draftTitle') }}</h3>
          <Textarea v-model="draftPrompt" rows="2" :placeholder="t('tasks.ai.draftPlaceholder')" maxlength="2000" data-testid="task-ai-draft-prompt" />
          <div class="row">
            <Button size="small" :loading="busy" :disabled="!draftPrompt.trim()" :label="t('tasks.ai.draftRun')" data-testid="task-ai-draft-run" @click="runDraft" />
            <Button v-if="draft" size="small" severity="success" :loading="busy" :label="t('tasks.ai.draftCreate')" data-testid="task-ai-draft-create" @click="createFromDraft" />
          </div>
          <p v-if="draft" class="draft-preview" dir="auto" data-testid="task-ai-draft-preview">
            <strong>{{ draft.title }}</strong>
            <span v-if="draft.notes"> — {{ draft.notes }}</span>
          </p>
        </div>

        <div class="block">
          <h3>{{ t('tasks.ai.assistTitle') }}</h3>
          <form class="row" @submit.prevent="runAssist">
            <input v-model="assistQuestion" type="text" maxlength="1000" dir="auto" :placeholder="t('tasks.ai.assistPlaceholder')" data-testid="task-ai-assist-q" />
            <Button type="submit" size="small" :loading="busy" :disabled="!assistQuestion.trim()" :label="t('ai.ask')" data-testid="task-ai-assist-run" />
          </form>
          <p v-if="assistAnswer" class="answer" dir="auto" data-testid="task-ai-assist-answer">{{ assistAnswer }}</p>
        </div>

        <div v-if="taskId" class="block">
          <div class="row-head">
            <h3>{{ t('tasks.ai.recommendTitle') }}</h3>
            <Button size="small" text icon="pi pi-refresh" :loading="busy" :aria-label="t('tasks.ai.refresh')" data-testid="task-ai-recommend-refresh" @click="loadRecommendations" />
          </div>
          <ul v-if="recommendations.length" class="recs">
            <li v-for="c in recommendations" :key="c.userId" data-testid="task-ai-recommend-row">
              <span>{{ c.name ?? c.userId }}</span>
              <span class="muted">{{ t('tasks.ai.openCount', { n: c.openTaskCount }) }} · {{ c.reason }}</span>
            </li>
          </ul>
          <p v-else class="muted">{{ t('tasks.ai.recommendEmpty') }}</p>
        </div>
      </template>
    </div>
  </section>
</template>

<style scoped>
.task-ai { display: grid; gap: var(--raavi-space-2); justify-items: start; inline-size: 100%; }
.panel { display: grid; gap: var(--raavi-space-3); inline-size: 100%; padding: var(--raavi-space-3); border: 1px solid var(--raavi-border); border-radius: var(--raavi-radius-sm); }
.block { display: grid; gap: var(--raavi-space-2); }
.block h3 { margin: 0; font-size: 1rem; }
.row-head { display: flex; align-items: center; justify-content: space-between; gap: var(--raavi-space-2); }
.row { display: flex; flex-wrap: wrap; gap: var(--raavi-space-2); align-items: center; }
.row input { flex: 1 1 14rem; font: inherit; padding: 0.4rem; }
.risks, .recs { list-style: none; margin: 0; padding: 0; display: grid; gap: var(--raavi-space-1); }
.risks li, .recs li { display: flex; flex-wrap: wrap; gap: var(--raavi-space-2); align-items: baseline; }
.muted { color: var(--raavi-text-muted); font-size: 0.9rem; }
.draft-preview { margin: 0; }
.answer { margin: 0; white-space: pre-wrap; border-inline-start: 3px solid var(--raavi-primary, #2563eb); padding-inline-start: var(--raavi-space-2); }
</style>