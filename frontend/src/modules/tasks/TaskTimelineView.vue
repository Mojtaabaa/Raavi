<script setup lang="ts">
import { computed, onMounted, ref, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import SelectButton from 'primevue/selectbutton'
import Button from 'primevue/button'
import Tag from 'primevue/tag'
import { tasksApi, type TaskTimeline, type TaskTimelineItem, type TaskTimelineNode } from '@/core/api/tasks'
import { addDays, daysBetween, toIso } from '@/modules/calendar/calendarMath'

const props = defineProps<{
  spaceKey: string
  filter: 'Open' | 'Done' | 'All'
  showArchived: boolean
}>()

const emit = defineEmits<{ fail: [unknown] }>()

const { t } = useI18n()

const timeline = ref<TaskTimeline | null>(null)
const loading = ref(true)
const scale = ref<'week' | 'day'>('week')
const scaleOptions = computed(() => [
  { value: 'week' as const, label: t('tasks.timelineWeek') },
  { value: 'day' as const, label: t('tasks.timelineDay') },
])

const windowFrom = ref(addDays(toIso(new Date()), -7))
const windowTo = ref(addDays(toIso(new Date()), 28))
const dragging = ref<{ item: TaskTimelineItem; startX: number; origStart: string | null; origDue: string | null } | null>(null)

async function load() {
  loading.value = true
  try {
    const status = props.filter === 'All' ? undefined : props.filter
    timeline.value = await tasksApi.timeline(props.spaceKey, windowFrom.value, windowTo.value, { status, archived: props.showArchived })
  } catch (e) {
    emit('fail', e)
  } finally {
    loading.value = false
  }
}

onMounted(load)
watch(() => [props.filter, props.showArchived, props.spaceKey, windowFrom.value, windowTo.value] as const, load)

type Row = { item: TaskTimelineItem; depth: number }

function flatten(nodes: TaskTimelineNode[], depth = 0): Row[] {
  const rows: Row[] = []
  for (const n of nodes) {
    rows.push({ item: n.item, depth })
    rows.push(...flatten(n.children, depth + 1))
  }
  return rows
}

const rows = computed(() => {
  if (!timeline.value) return []
  const dated = flatten(timeline.value.roots)
  const undated = timeline.value.undated.map((item) => ({ item, depth: 0 }))
  return [...dated, ...undated]
})

const totalDays = computed(() => Math.max(1, daysBetween(windowFrom.value, windowTo.value) + 1))

const titleById = computed(() => {
  const map = new Map<string, string>()
  for (const r of rows.value) map.set(r.item.id, r.item.title)
  return map
})

function predecessors(taskId: string) {
  return (timeline.value?.dependencies ?? []).filter((d) => d.successorTaskId === taskId)
}

function barStyle(item: TaskTimelineItem) {
  if (!item.startDate && !item.dueDate) return null
  const start = item.startDate ?? item.dueDate!
  const end = item.dueDate ?? item.startDate!
  const left = Math.max(0, daysBetween(windowFrom.value, start < windowFrom.value ? windowFrom.value : start))
  const width = Math.max(1, daysBetween(start, end) + 1)
  return {
    insetInlineStart: `${(100 * left) / totalDays.value}%`,
    inlineSize: `${(100 * width) / totalDays.value}%`,
  }
}

function shiftWindow(delta: number) {
  windowFrom.value = addDays(windowFrom.value, delta)
  windowTo.value = addDays(windowTo.value, delta)
}

async function reschedule(item: TaskTimelineItem, delta: number) {
  if (!item.canEdit || delta === 0) return
  try {
    const task = await tasksApi.one(item.id)
    const startDate = task.startDate ? addDays(task.startDate, delta) : null
    const dueDate = task.dueDate ? addDays(task.dueDate, delta) : startDate
    await tasksApi.update(task, {
      title: task.title,
      notes: task.notes,
      assigneeId: task.assigneeId,
      dueDate,
      startDate,
      contentId: task.contentId,
      priority: task.priority,
      parentTaskId: task.parentTaskId,
      progressPercent: task.progressPercent,
      originalEstimateMinutes: task.originalEstimateMinutes,
      remainingEstimateMinutes: task.remainingEstimateMinutes,
      blockCompleteWhenOpenChildren: task.blockCompleteWhenOpenChildren,
      blockCompleteWhenMandatoryIncomplete: task.blockCompleteWhenMandatoryIncomplete,
    })
    await load()
  } catch (e) {
    emit('fail', e)
  }
}

function onBarDragStart(e: MouseEvent, item: TaskTimelineItem) {
  if (!item.canEdit || (!item.startDate && !item.dueDate)) return
  dragging.value = { item, startX: e.clientX, origStart: item.startDate, origDue: item.dueDate }
  window.addEventListener('mouseup', onBarDragEnd)
}

async function onBarDragEnd(e: MouseEvent) {
  const drag = dragging.value
  dragging.value = null
  window.removeEventListener('mouseup', onBarDragEnd)
  if (!drag) return
  const track = (e.target as HTMLElement | null)?.closest('[data-testid="timeline-track"]') as HTMLElement | null
  const width = track?.clientWidth ?? 600
  const deltaPx = e.clientX - drag.startX
  const deltaDays = Math.round((deltaPx / width) * totalDays.value)
  await reschedule(drag.item, deltaDays)
}

const columnLabels = computed(() => {
  const labels: string[] = []
  const step = scale.value === 'week' ? 7 : 1
  for (let d = windowFrom.value, i = 0; d <= windowTo.value; d = addDays(d, step), i++) {
    labels.push(d)
    if (i > 60) break
  }
  return labels
})
</script>

<template>
  <div class="timeline-wrap" data-testid="task-timeline">
    <div class="timeline-tools">
      <SelectButton v-model="scale" :options="scaleOptions" option-label="label" option-value="value" :allow-empty="false" data-testid="timeline-scale" />
      <Button icon="pi pi-chevron-left" text rounded :aria-label="t('calendar.prev')" @click="shiftWindow(scale === 'week' ? -7 : -1)" />
      <Button icon="pi pi-chevron-right" text rounded :aria-label="t('calendar.next')" @click="shiftWindow(scale === 'week' ? 7 : 1)" />
      <span class="muted range">{{ windowFrom }} – {{ windowTo }}</span>
    </div>
    <p v-if="loading" class="muted">{{ t('common.loading') }}</p>
    <div v-else class="timeline-grid">
      <div class="head-row">
        <span class="tree-head">{{ t('tasks.title') }}</span>
        <div class="track-head">
          <span v-for="d in columnLabels" :key="d" class="col-head">{{ d.slice(5) }}</span>
        </div>
      </div>
      <div v-for="row in rows" :key="row.item.id" class="gantt-row" data-testid="timeline-row">
        <div class="tree-cell" :style="{ paddingInlineStart: `calc(${row.depth} * var(--raavi-space-3))` }">
          <span dir="auto" class="row-title">{{ row.item.title }}</span>
          <span v-for="d in predecessors(row.item.id)" :key="d.id" class="dep muted">
            ← {{ titleById.get(d.predecessorTaskId) ?? d.predecessorTaskId }}
          </span>
          <Tag v-if="row.item.workflowStatus" severity="secondary" :value="row.item.workflowStatus.name" />
        </div>
        <div class="track" data-testid="timeline-track">
          <div
            v-if="barStyle(row.item)"
            class="bar"
            :style="{ ...(barStyle(row.item) ?? {}), ...(row.item.workflowStatus?.color ? { background: row.item.workflowStatus.color } : {}) }"
            :title="t('tasks.timelineBarHint')"
            @mousedown="onBarDragStart($event, row.item)"
          >
            <span v-if="row.item.progressPercent != null" class="progress" :style="{ inlineSize: `${row.item.progressPercent}%` }" />
          </div>
          <span v-else class="muted no-bar">{{ t('tasks.timelineNoDates') }}</span>
        </div>
      </div>
    </div>
  </div>
</template>

<style scoped>
.timeline-wrap { display: flex; flex-direction: column; gap: var(--raavi-space-2); }
.timeline-tools { display: flex; flex-wrap: wrap; align-items: center; gap: var(--raavi-space-2); }
.range { font-size: var(--raavi-text-sm); }
.timeline-grid { overflow-x: auto; border: 1px solid var(--p-content-border-color); border-radius: var(--p-border-radius); }
.head-row, .gantt-row { display: grid; grid-template-columns: minmax(12rem, 22rem) 1fr; border-block-end: 1px solid var(--p-content-border-color); }
.head-row { background: var(--p-content-background); font-size: var(--raavi-text-sm); }
.tree-head { padding: var(--raavi-space-2); font-weight: 600; }
.track-head { display: flex; min-inline-size: 32rem; }
.col-head { flex: 1; text-align: center; padding: var(--raavi-space-1); color: var(--p-text-muted-color); font-size: var(--raavi-text-xs); }
.tree-cell { padding: var(--raavi-space-2); display: flex; flex-direction: column; gap: var(--raavi-space-1); }
.row-title { font-weight: 500; }
.dep { font-size: var(--raavi-text-xs); }
.track { position: relative; min-block-size: 2.5rem; min-inline-size: 32rem; background: repeating-linear-gradient(
  to right,
  transparent,
  transparent calc(100% / 12 - 1px),
  var(--p-content-border-color) calc(100% / 12 - 1px),
  var(--p-content-border-color) calc(100% / 12)
); }
.bar {
  position: absolute;
  inset-block: 0.35rem;
  border-radius: var(--p-border-radius);
  background: var(--p-primary-color);
  cursor: grab;
  min-inline-size: 4px;
}
.bar .progress { display: block; block-size: 100%; background: color-mix(in srgb, #000 25%, transparent); border-radius: inherit; }
.no-bar { position: absolute; inset: var(--raavi-space-2); font-size: var(--raavi-text-sm); }
</style>