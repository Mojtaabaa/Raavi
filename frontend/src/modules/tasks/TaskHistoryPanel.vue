<script setup lang="ts">
import { computed, onMounted, ref, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import { useToast } from 'primevue/usetoast'
import Tag from 'primevue/tag'
import { tasksApi, type TaskActivity, type TaskAssignee, type TaskTimeSummary } from '@/core/api/tasks'
import { errorMessage } from '@/core/api/errors'
import { formatDuration } from '@/modules/tasks/duration'
import { formatDate } from '@/core/i18n/locales'
import { useLocaleStore } from '@/stores/locale'

const props = defineProps<{ taskId: string }>()
const { t, te, d } = useI18n()
const toast = useToast()
const locale = useLocaleStore()

const loading = ref(true)
const activity = ref<TaskActivity[]>([])
const time = ref<TaskTimeSummary | null>(null)
const assigneeHistory = ref<TaskAssignee[]>([])

const fail = (e: unknown) => toast.add({ severity: 'error', summary: errorMessage(e, t, te), life: 6000 })

function activityLabel(kind: string): string {
  const key = `tasks.activityKind.${kind.replace(/\./g, '_')}`
  return te(key) ? t(key) : kind
}

const timeline = computed(() => {
  const rows: { id: string; at: string; title: string; kind: string; actor: string }[] = []
  for (const e of activity.value) {
    rows.push({
      id: e.id,
      at: e.occurredAt,
      title: e.title,
      kind: e.kind,
      actor: e.actorName ?? e.actorId,
    })
  }
  if (time.value) {
    for (const e of time.value.items) {
      rows.push({
        id: `time-${e.id}`,
        at: e.createdAt,
        title: t('tasks.historyTimeRow', {
          minutes: formatDuration(e.durationMinutes, t),
          date: e.workDate,
          note: e.description?.trim() || t('tasks.historyNoNote'),
        }),
        kind: 'task.time.logged',
        actor: e.userName ?? e.userId,
      })
    }
  }
  return rows.sort((a, b) => (a.at < b.at ? 1 : a.at > b.at ? -1 : 0))
})

async function load() {
  loading.value = true
  try {
    const [act, tm, hist] = await Promise.all([
      tasksApi.activity(props.taskId, 80),
      tasksApi.time(props.taskId),
      tasksApi.assignees(props.taskId, true),
    ])
    activity.value = act
    time.value = tm
    assigneeHistory.value = hist.filter((a) => a.removedAt)
  } catch (e) {
    fail(e)
  } finally {
    loading.value = false
  }
}

onMounted(load)
watch(() => props.taskId, load)
</script>

<template>
  <section class="history" data-testid="task-history-panel">
    <p v-if="loading" class="muted">{{ t('common.loading') }}</p>
    <template v-else>
      <h3>{{ t('tasks.tabHistory') }}</h3>
      <p v-if="!timeline.length" class="muted">{{ t('tasks.noActivity') }}</p>
      <ul v-else class="feed" data-testid="task-history-feed">
        <li v-for="row in timeline" :key="row.id" class="feed-item">
          <time class="when" :datetime="row.at">{{ d(row.at, 'short') }}</time>
          <div class="body">
            <Tag severity="secondary" :value="activityLabel(row.kind)" />
            <span class="actor">{{ row.actor }}</span>
            <p class="title" dir="auto">{{ row.title }}</p>
          </div>
        </li>
      </ul>

      <h3 v-if="assigneeHistory.length">{{ t('tasks.assigneeHistory') }}</h3>
      <ul v-if="assigneeHistory.length" class="assign-hist">
        <li v-for="(a, i) in assigneeHistory" :key="`${a.userId}-${a.assignedAt}-${i}`">
          {{ a.name ?? a.userId }}
          <Tag severity="secondary" :value="te(`tasks.role${a.role}`) ? t(`tasks.role${a.role}`) : a.role" />
          <span v-if="a.assignedAt" class="muted">
            {{ formatDate(a.assignedAt, locale.locale, { dateStyle: 'medium', timeStyle: 'short' }) }}
          </span>
        </li>
      </ul>
    </template>
  </section>
</template>

<style scoped>
.history {
  display: grid;
  gap: var(--raavi-space-3);
}
h3 {
  margin: 0;
  font-size: 0.95rem;
}
.feed {
  list-style: none;
  margin: 0;
  padding: 0;
  display: grid;
  gap: var(--raavi-space-2);
}
.feed-item {
  display: grid;
  grid-template-columns: minmax(5rem, auto) 1fr;
  gap: var(--raavi-space-2);
  padding: var(--raavi-space-2);
  border: 1px solid var(--raavi-border);
  border-radius: var(--raavi-radius-sm);
  background: var(--raavi-surface-2);
}
.when {
  font-size: 0.8rem;
  color: var(--raavi-text-muted);
}
.body {
  display: grid;
  gap: 0.25rem;
  min-inline-size: 0;
}
.actor {
  font-size: 0.85rem;
  font-weight: 600;
}
.title {
  margin: 0;
  font-size: 0.9rem;
  overflow-wrap: anywhere;
}
.assign-hist {
  list-style: none;
  margin: 0;
  padding: 0;
  display: grid;
  gap: 0.35rem;
  font-size: 0.9rem;
}
.muted {
  color: var(--raavi-text-muted);
}
</style>