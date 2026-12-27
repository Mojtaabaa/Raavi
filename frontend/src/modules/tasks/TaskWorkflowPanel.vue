<script setup lang="ts">
import { onMounted, ref, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import { useRouter } from 'vue-router'
import Button from 'primevue/button'
import Tag from 'primevue/tag'
import { tasksApi, type Task, type TaskTransitionOption } from '@/core/api/tasks'
const props = defineProps<{
  task: Task
  canEdit: boolean
}>()

const emit = defineEmits<{
  refreshed: [task: Task]
  fail: [unknown]
}>()

const { t } = useI18n()
const router = useRouter()

const allowed = ref<TaskTransitionOption[]>([])
const loading = ref(true)
const busy = ref(false)

async function load() {
  loading.value = true
  try {
    const res = await tasksApi.listTransitions(props.task.id)
    allowed.value = res.allowed
  } catch (e) {
    allowed.value = []
    emit('fail', e)
  } finally {
    loading.value = false
  }
}

async function applyTransition(opt: TaskTransitionOption) {
  if (!props.canEdit || busy.value) return
  busy.value = true
  try {
    await tasksApi.transition(
      props.task.id,
      { toStatusId: opt.toStatusId, transitionKey: opt.key ?? undefined },
      props.task.revision,
    )
    const updated = await tasksApi.one(props.task.id)
    emit('refreshed', updated)
    await load()
  } catch (e) {
    emit('fail', e)
  } finally {
    busy.value = false
  }
}

function openWorkflowAdmin() {
  void router.push({ name: 'space-settings', params: { key: props.task.spaceKey }, query: { tab: 'taskWorkflow' } })
}

onMounted(() => void load())
watch(() => [props.task.id, props.task.revision, props.task.workflowStatus?.id] as const, () => void load())
</script>

<template>
  <section class="workflow" data-testid="task-workflow-panel">
    <div class="head">
      <h3>{{ t('tasks.workflow.onTask') }}</h3>
      <Button type="button" text size="small" icon="pi pi-cog" :label="t('tasks.workflow.manage')" @click="openWorkflowAdmin" />
    </div>
    <p v-if="loading" class="muted">{{ t('common.loading') }}</p>
    <template v-else>
      <p class="current">
        <span class="muted">{{ t('tasks.workflow.current') }}</span>
        <Tag
          v-if="task.workflowStatus"
          :value="task.workflowStatus.name"
          :style="task.workflowStatus.color ? { background: task.workflowStatus.color, color: '#fff' } : undefined"
          severity="info"
        />
        <Tag v-else severity="secondary" :value="t('tasks.workflow.none')" />
      </p>
      <p v-if="!allowed.length && canEdit" class="muted">{{ t('tasks.workflow.noTransitions') }}</p>
      <ul v-if="allowed.length && canEdit" class="opts">
        <li v-for="opt in allowed" :key="`${opt.toStatusId}-${opt.key ?? ''}`">
          <Button
            type="button"
            size="small"
            :loading="busy"
            icon="pi pi-arrow-right"
            :label="opt.name"
            data-testid="task-workflow-transition"
            @click="applyTransition(opt)"
          />
        </li>
      </ul>
      <p v-else-if="allowed.length && !canEdit" class="muted">{{ t('tasks.workflow.viewOnly') }}</p>
    </template>
  </section>
</template>

<style scoped>
.workflow {
  border: 1px solid var(--raavi-border);
  border-radius: var(--raavi-radius-sm);
  padding: var(--raavi-space-2);
  margin-block-end: var(--raavi-space-2);
  background: var(--raavi-hover);
}
.head {
  display: flex;
  justify-content: space-between;
  align-items: center;
  gap: var(--raavi-space-2);
  flex-wrap: wrap;
}
h3 {
  margin: 0;
  font-size: 0.95rem;
}
.current {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  gap: var(--raavi-space-2);
  margin: var(--raavi-space-2) 0 0;
}
.opts {
  list-style: none;
  margin: var(--raavi-space-2) 0 0;
  padding: 0;
  display: flex;
  flex-wrap: wrap;
  gap: var(--raavi-space-2);
}
.muted {
  color: var(--raavi-text-muted);
  font-size: 0.9rem;
  margin: var(--raavi-space-2) 0 0;
}
</style>