<script setup lang="ts">
import UserAvatar from '@/app/UserAvatar.vue'
import { onMounted, ref, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import Tag from 'primevue/tag'
import Button from 'primevue/button'
import { tasksApi, type Task, type TaskBoardColumn, type TaskPriority } from '@/core/api/tasks'
import { errorMessage } from '@/core/api/errors'
import { formatDate } from '@/core/i18n/locales'
import { useLocaleStore } from '@/stores/locale'
import { formatDuration } from '@/modules/tasks/duration'

const props = defineProps<{
  spaceKey: string
  filter: 'Open' | 'Done' | 'All'
  showArchived: boolean
  categoryId?: string | null
}>()

const emit = defineEmits<{ fail: [unknown] }>()

const { t, te } = useI18n()
const locale = useLocaleStore()

const lanes = ref<TaskBoardColumn[]>([])
const loading = ref(true)
const loadingMore = ref<string | null>(null)
const dragging = ref<Task | null>(null)
const moving = ref(false)

const dueLabel = (d: string | null) => (d ? formatDate(`${d}T00:00:00Z`, locale.locale, { dateStyle: 'medium', timeZone: 'UTC' }) : '')
const people = (task: Task) => (task.assignees?.length ? task.assignees : task.assigneeId ? [{ userId: task.assigneeId, name: task.assigneeName, role: 'Responsible', isPrimary: true }] : [])

async function load() {
  loading.value = true
  try {
    const status = props.filter === 'All' ? undefined : props.filter
    const board = await tasksApi.board(props.spaceKey, {
      status,
      archived: props.showArchived,
      category: props.categoryId ?? undefined,
    })
    lanes.value = board.columns.map((c) => ({ ...c, items: [...c.items] }))
  } catch (e) {
    emit('fail', e)
  } finally {
    loading.value = false
  }
}

onMounted(load)
watch(() => [props.filter, props.showArchived, props.spaceKey, props.categoryId] as const, load)

async function loadMore(col: TaskBoardColumn) {
  if (!col.nextCursor || loadingMore.value) return
  loadingMore.value = col.status.id
  try {
    const status = props.filter === 'All' ? undefined : props.filter
    const page = await tasksApi.boardColumn(props.spaceKey, col.status.id, {
      cursor: col.nextCursor,
      status,
      archived: props.showArchived,
      category: props.categoryId ?? undefined,
    })
    col.items.push(...page.items)
    col.nextCursor = page.nextCursor
  } catch (e) {
    emit('fail', e)
  } finally {
    loadingMore.value = null
  }
}

function canDrag(task: Task) {
  return task.rights.canComplete && !task.archivedAt
}

function onDragStart(task: Task, e: DragEvent) {
  if (!canDrag(task)) {
    e.preventDefault()
    return
  }
  dragging.value = task
}

async function dropOn(statusId: string) {
  const task = dragging.value
  dragging.value = null
  if (!task || moving.value || task.workflowStatus?.id === statusId) return
  moving.value = true
  try {
    await tasksApi.transition(task.id, { toStatusId: statusId }, task.revision)
    await load()
  } catch (e) {
    emit('fail', e)
    await load()
  } finally {
    moving.value = false
  }
}

const priorityLabel = (p: TaskPriority) => t(`tasks.priority${p || 'Normal'}`)
</script>

<template>
  <p v-if="loading" class="muted" role="status">{{ t('common.loading') }}</p>
  <p v-else-if="!lanes.length" class="muted" data-testid="board-empty">{{ t('tasks.noneSpace') }}</p>
  <div v-else class="board" data-testid="task-board" :aria-busy="moving">
    <section
      v-for="col in lanes"
      :key="col.status.id"
      class="lane"
      :aria-label="col.status.name"
      data-testid="lane"
      @dragover.prevent
      @drop.prevent="dropOn(col.status.id)"
    >
      <h2 class="lane-head">
        <span class="lane-title" :style="col.status.color ? { borderColor: col.status.color } : undefined">{{ col.status.name }}</span>
        <span class="muted">({{ col.total }})</span>
      </h2>
      <article
        v-for="task in col.items"
        :key="task.id"
        class="card"
        :draggable="canDrag(task)"
        data-testid="card"
        @dragstart="onDragStart(task, $event)"
        @dragend="dragging = null"
      >
        <strong class="card-title" dir="auto">{{ task.title }}</strong>
        <p class="meta">
          <Tag :value="priorityLabel(task.priority)" :severity="task.priority === 'Highest' || task.priority === 'High' ? 'warn' : 'secondary'" />
          <Tag v-if="task.isOverdue" severity="danger" :value="t('tasks.overdue')" />
          <Tag v-if="task.archivedAt" severity="contrast" :value="t('tasks.archived')" />
          <span v-if="task.dueDate">{{ t('tasks.due', { date: dueLabel(task.dueDate) }) }}</span>
          <span v-if="task.originalEstimateMinutes != null">{{ t('tasks.estimateShort', { value: formatDuration(task.originalEstimateMinutes, t) }) }}</span>
          <span v-for="a in people(task)" :key="`${a.userId}-${a.role}`" class="who">
            · <UserAvatar :user-id="a.userId" :name="a.name" :size="20" />
            {{ a.name }}
            <small v-if="a.role">({{ te(`tasks.role${a.role}`) ? t(`tasks.role${a.role}`) : a.role }})</small>
          </span>
        </p>
      </article>
      <Button
        v-if="col.nextCursor"
        text
        size="small"
        class="load-more"
        :loading="loadingMore === col.status.id"
        :label="t('tasks.boardLoadMore', { n: col.total - col.items.length })"
        data-testid="board-load-more"
        @click="loadMore(col)"
      />
    </section>
  </div>
</template>

<style scoped>
.board {
  display: flex;
  gap: var(--raavi-space-3);
  overflow-x: auto;
  align-items: flex-start;
  padding-block-end: var(--raavi-space-2);
}
.lane {
  flex: 0 0 min(18rem, 85vw);
  padding: var(--raavi-space-2);
  background: var(--p-content-background);
  border: 1px solid var(--p-content-border-color);
  border-radius: var(--p-border-radius);
  min-block-size: 6rem;
}
.lane-head {
  font-size: var(--raavi-text-sm);
  margin: 0 0 var(--raavi-space-2);
  display: flex;
  gap: var(--raavi-space-1);
  align-items: baseline;
}
.lane-title {
  border-inline-start: 4px solid var(--p-primary-color);
  padding-inline-start: var(--raavi-space-2);
}
.card {
  padding: var(--raavi-space-2);
  margin-block-end: var(--raavi-space-2);
  border: 1px solid var(--p-content-border-color);
  border-radius: var(--p-border-radius);
  background: var(--p-surface-0);
  cursor: grab;
}
.card[draggable='false'] {
  cursor: default;
  opacity: 0.85;
}
.card-title {
  display: block;
  margin-block-end: var(--raavi-space-1);
}
.meta {
  display: flex;
  flex-wrap: wrap;
  gap: var(--raavi-space-1);
  align-items: center;
  font-size: var(--raavi-text-sm);
  margin: 0;
}
.who {
  display: inline-flex;
  align-items: center;
  gap: var(--raavi-space-1);
}
</style>