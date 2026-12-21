<script setup lang="ts">
import { computed } from 'vue'
import { useI18n } from 'vue-i18n'
import type { Task } from '@/core/api/tasks'
import { computeTaskListMetrics } from '@/modules/tasks/taskListMetrics'

const props = defineProps<{ tasks: Task[]; todayIso: string }>()
const emit = defineEmits<{ filter: [token: 'overdue' | 'today' | 'week' | 'unassigned' | 'sla' | 'important' | 'attachment'] }>()

const { t } = useI18n()

const m = computed(() => computeTaskListMetrics(props.tasks, props.todayIso))

const priorityBars = computed(() => {
  const levels = ['Highest', 'High', 'Normal', 'Low', 'Lowest'] as const
  const max = Math.max(1, ...levels.map((p) => m.value.priority[p]))
  return levels.map((p) => ({
    key: p,
    n: m.value.priority[p],
    pct: Math.round((m.value.priority[p] / max) * 100),
    label: t(`tasks.priority${p}`),
  }))
})

const ringStyle = computed(() => {
  const openPct = m.value.statusOpenPct
  return { background: `conic-gradient(var(--p-primary-color) 0 ${openPct}%, var(--raavi-border) ${openPct}% 100%)` }
})
</script>

<template>
  <section class="kpi-bar" data-testid="task-inbox-kpi" :aria-label="t('tasks.inboxKpiAria')">
    <div class="kpi-layout">
      <div class="ring-wrap" :aria-label="t('tasks.kpiStatusRing', { open: m.open, total: m.total })">
        <div class="ring" :style="ringStyle">
          <div class="ring-hole">
            <span class="val">{{ m.open }}</span>
            <span class="lbl">{{ t('tasks.kpiOpen') }}</span>
          </div>
        </div>
      </div>
      <ul class="cards">
        <li>
          <button type="button" class="card warn" data-testid="kpi-overdue" @click="emit('filter', 'overdue')">
            <span class="val">{{ m.overdue }}</span>
            <span class="lbl">{{ t('tasks.kpiOverdue') }}</span>
          </button>
        </li>
        <li>
          <button type="button" class="card" @click="emit('filter', 'today')">
            <span class="val">{{ m.dueToday }}</span>
            <span class="lbl">{{ t('tasks.kpiDueToday') }}</span>
          </button>
        </li>
        <li>
          <button type="button" class="card" @click="emit('filter', 'week')">
            <span class="val">{{ m.dueWeek }}</span>
            <span class="lbl">{{ t('tasks.kpiDueWeek') }}</span>
          </button>
        </li>
        <li>
          <button type="button" class="card" @click="emit('filter', 'important')">
            <span class="val">{{ m.high }}</span>
            <span class="lbl">{{ t('tasks.kpiImportant') }}</span>
          </button>
        </li>
        <li v-if="m.withAttachments > 0">
          <button type="button" class="card" data-testid="kpi-attachments" @click="emit('filter', 'attachment')">
            <span class="val">{{ m.withAttachments }}</span>
            <span class="lbl">{{ t('tasks.kpiAttachments') }}</span>
          </button>
        </li>
        <li>
          <button type="button" class="card" @click="emit('filter', 'unassigned')">
            <span class="val">{{ m.unassigned }}</span>
            <span class="lbl">{{ t('tasks.kpiUnassigned') }}</span>
          </button>
        </li>
        <li v-if="m.sla > 0">
          <button type="button" class="card warn" @click="emit('filter', 'sla')">
            <span class="val">{{ m.sla }}</span>
            <span class="lbl">{{ t('tasks.kpiSla') }}</span>
          </button>
        </li>
        <li v-if="m.avgProgress != null" class="card static">
          <span class="val">{{ m.avgProgress }}%</span>
          <span class="lbl">{{ t('tasks.kpiAvgProgress') }}</span>
        </li>
        <li v-if="m.done > 0" class="card static muted-card">
          <span class="val">{{ m.done }}</span>
          <span class="lbl">{{ t('tasks.kpiDoneVisible') }}</span>
        </li>
      </ul>
    </div>
    <div v-if="m.total > 0" class="status-split">
      <p class="chart-title">{{ t('tasks.kpiStatusSplit') }}</p>
      <div class="split-track" role="presentation">
        <span class="open" :style="{ flex: m.open }" />
        <span class="done" :style="{ flex: m.done }" />
      </div>
      <p class="split-legend muted">
        <span>{{ t('tasks.kpiOpen') }}: {{ m.open }}</span>
        <span>{{ t('tasks.kpiDoneVisible') }}: {{ m.done }}</span>
      </p>
    </div>
    <div v-if="m.open > 0" class="chart">
      <p class="chart-title">{{ t('tasks.kpiPriorityChart') }}</p>
      <ul class="bars">
        <li v-for="b in priorityBars" :key="b.key">
          <span class="bar-lbl">{{ b.label }}</span>
          <span class="bar-track" role="presentation"><i :style="{ inlineSize: `${b.pct}%` }" /></span>
          <span class="bar-n">{{ b.n }}</span>
        </li>
      </ul>
    </div>
    <p class="kpi-hint muted">{{ t('tasks.kpiFilterHint') }}</p>
  </section>
</template>

<style scoped>
.kpi-bar {
  display: grid;
  gap: var(--raavi-space-2);
  padding: var(--raavi-space-3);
  border: 1px solid var(--raavi-border);
  border-radius: var(--raavi-radius-md);
  background: linear-gradient(180deg, color-mix(in srgb, var(--p-primary-color) 5%, var(--raavi-surface)), var(--raavi-surface));
  box-shadow: var(--raavi-shadow-1);
}
.kpi-layout {
  display: flex;
  flex-wrap: wrap;
  gap: var(--raavi-space-3);
  align-items: center;
}
.ring-wrap {
  flex: none;
}
.ring {
  inline-size: 5.5rem;
  block-size: 5.5rem;
  border-radius: 50%;
  display: grid;
  place-items: center;
}
.ring-hole {
  inline-size: 4.1rem;
  block-size: 4.1rem;
  border-radius: 50%;
  background: var(--raavi-surface);
  display: grid;
  place-content: center;
  text-align: center;
  gap: 0.05rem;
}
.cards {
  list-style: none;
  margin: 0;
  padding: 0;
  display: grid;
  gap: var(--raavi-space-2);
  grid-template-columns: repeat(auto-fill, minmax(6.5rem, 1fr));
  flex: 1;
  min-inline-size: min(100%, 16rem);
}
.card {
  padding: var(--raavi-space-2);
  border-radius: var(--raavi-radius-sm);
  border: 1px solid var(--raavi-border);
  background: color-mix(in srgb, var(--p-primary-color) 6%, var(--raavi-surface));
  display: grid;
  gap: 0.15rem;
  text-align: center;
  font: inherit;
  color: inherit;
  cursor: pointer;
  transition: border-color 0.15s, transform 0.1s;
}
.card:hover {
  border-color: var(--p-primary-color);
  transform: translateY(-1px);
}
.card.static {
  cursor: default;
}
.card.static:hover {
  transform: none;
  border-color: var(--raavi-border);
}
.card.warn {
  background: color-mix(in srgb, var(--p-red-500, #dc2626) 10%, var(--raavi-surface));
  border-color: color-mix(in srgb, var(--p-red-500, #dc2626) 35%, var(--raavi-border));
}
.card.muted-card {
  background: var(--raavi-hover);
}
.val {
  font-size: 1.35rem;
  font-weight: 700;
  line-height: 1.1;
}
.lbl {
  font-size: 0.75rem;
  color: var(--raavi-text-muted);
}
.chart-title {
  margin: 0 0 var(--raavi-space-1);
  font-size: 0.85rem;
  color: var(--raavi-text-muted);
}
.bars {
  list-style: none;
  margin: 0;
  padding: 0;
  display: grid;
  gap: 0.35rem;
}
.bars li {
  display: grid;
  grid-template-columns: minmax(4.5rem, 6rem) 1fr 1.5rem;
  gap: var(--raavi-space-2);
  align-items: center;
  font-size: 0.82rem;
}
.bar-track {
  block-size: 0.45rem;
  border-radius: 999px;
  background: var(--raavi-border);
  overflow: hidden;
  display: block;
}
.bar-track i {
  display: block;
  block-size: 100%;
  background: var(--p-primary-color);
  border-radius: inherit;
  min-inline-size: 2px;
}
.bar-n {
  text-align: end;
  color: var(--raavi-text-muted);
}
.status-split {
  margin-block-start: var(--raavi-space-1);
}
.split-track {
  display: flex;
  block-size: 0.5rem;
  border-radius: 999px;
  overflow: hidden;
  background: var(--raavi-border);
}
.split-track .open {
  background: var(--p-primary-color);
  min-inline-size: 2px;
}
.split-track .done {
  background: color-mix(in srgb, var(--p-green-500, #16a34a) 70%, var(--raavi-border));
  min-inline-size: 2px;
}
.split-legend {
  display: flex;
  flex-wrap: wrap;
  gap: var(--raavi-space-3);
  margin: 0.35rem 0 0;
  font-size: 0.78rem;
}
.kpi-hint {
  margin: 0;
  font-size: 0.78rem;
}
.muted {
  color: var(--raavi-text-muted);
}
</style>