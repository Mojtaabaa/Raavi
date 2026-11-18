<script setup lang="ts">
import { computed, onMounted, ref, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import SelectButton from 'primevue/selectbutton'
import UserAvatar from '@/app/UserAvatar.vue'
import { tasksApi, type TaskWorkload, type TaskWorkloadBucket } from '@/core/api/tasks'
import { addDays, toIso } from '@/modules/calendar/calendarMath'
import { formatDuration } from '@/modules/tasks/duration'
import CalendarDateInput from '@/app/CalendarDateInput.vue'

const props = defineProps<{
  spaceKey: string
  showArchived: boolean
}>()

const emit = defineEmits<{ fail: [unknown] }>()

const { t } = useI18n()

const workload = ref<TaskWorkload | null>(null)
const loading = ref(true)
const bucketMode = ref<'week' | 'day'>('week')
const bucketOptions = computed(() => [
  { value: 'week' as const, label: t('tasks.workloadWeek') },
  { value: 'day' as const, label: t('tasks.workloadDay') },
])

const windowFrom = ref(addDays(toIso(new Date()), -7))
const windowTo = ref(addDays(toIso(new Date()), 21))

const selected = ref<{ userId: string; bucket: TaskWorkloadBucket } | null>(null)

async function load() {
  loading.value = true
  selected.value = null
  try {
    workload.value = await tasksApi.workload(props.spaceKey, windowFrom.value, windowTo.value, {
      bucket: bucketMode.value,
      archived: props.showArchived,
    })
  } catch (e) {
    emit('fail', e)
  } finally {
    loading.value = false
  }
}

onMounted(load)
watch(() => [props.spaceKey, props.showArchived, windowFrom.value, windowTo.value, bucketMode.value] as const, load)

const columns = computed(() => workload.value?.users[0]?.buckets ?? [])

function cellClass(b: TaskWorkloadBucket) {
  if (b.overloaded) return 'overload'
  if (b.allocatedMinutes > 0) return 'alloc'
  return ''
}

function selectCell(userId: string, bucket: TaskWorkloadBucket) {
  if (bucket.allocatedMinutes === 0 && bucket.actualMinutes === 0) {
    selected.value = null
    return
  }
  selected.value = { userId, bucket }
}
</script>

<template>
  <div class="workload" data-testid="task-workload">
    <div class="tools">
      <SelectButton v-model="bucketMode" :options="bucketOptions" option-label="label" option-value="value" :allow-empty="false" />
      <label class="range">
        <span class="sr-only">{{ t('tasks.workloadFrom') }}</span>
        <CalendarDateInput v-model="windowFrom" data-testid="workload-from" />
      </label>
      <label class="range">
        <span class="sr-only">{{ t('tasks.workloadTo') }}</span>
        <CalendarDateInput v-model="windowTo" data-testid="workload-to" />
      </label>
    </div>

    <p class="legend muted">
      <span>{{ t('tasks.workloadLegendAllocated') }}</span>
      ·
      <span>{{ t('tasks.workloadLegendActual') }}</span>
    </p>

    <p v-if="loading" class="muted">{{ t('common.loading') }}</p>
    <p v-else-if="!workload?.users.length" class="muted" data-testid="workload-empty">{{ t('tasks.workloadEmpty') }}</p>

    <div v-else class="scroll">
      <table class="grid">
        <thead>
          <tr>
            <th scope="col">{{ t('tasks.workloadPerson') }}</th>
            <th v-for="c in columns" :key="c.periodStart" scope="col">
              {{ c.periodStart === c.periodEnd ? c.periodStart : `${c.periodStart} – ${c.periodEnd}` }}
            </th>
          </tr>
        </thead>
        <tbody>
          <tr v-for="u in workload!.users" :key="u.userId">
            <th scope="row" class="person">
              <UserAvatar :user-id="u.userId" :name="u.userName" :size="24" />
              {{ u.userName ?? u.userId }}
              <span v-if="u.overloaded" class="flag">{{ t('tasks.workloadOverloaded') }}</span>
            </th>
            <td
              v-for="b in u.buckets"
              :key="b.periodStart"
              :class="['cell', cellClass(b)]"
              tabindex="0"
              role="button"
              :aria-pressed="selected?.userId === u.userId && selected?.bucket.periodStart === b.periodStart"
              @click="selectCell(u.userId, b)"
              @keyup.enter="selectCell(u.userId, b)"
            >
              <span class="alloc-line">{{ formatDuration(b.allocatedMinutes, t) }}</span>
              <span class="actual-line muted">/ {{ formatDuration(b.actualMinutes, t) }}</span>
              <span class="cap-line muted">· {{ formatDuration(b.capacityMinutes, t) }}</span>
            </td>
          </tr>
        </tbody>
      </table>
    </div>

    <aside v-if="selected" class="panel" data-testid="workload-detail">
      <h2>{{ t('tasks.workloadDetailTitle') }}</h2>
      <p class="muted">
        {{ selected.bucket.periodStart }}
        <template v-if="selected.bucket.periodStart !== selected.bucket.periodEnd"> – {{ selected.bucket.periodEnd }}</template>
      </p>
      <ul class="contrib">
        <li v-for="c in selected.bucket.contributions" :key="c.taskId">
          <span dir="auto">{{ c.title }}</span>
          <span>{{ formatDuration(c.allocatedMinutes, t) }}</span>
        </li>
      </ul>
      <p v-if="!selected.bucket.contributions.length" class="muted">{{ t('tasks.workloadNoContributions') }}</p>
    </aside>
  </div>
</template>

<style scoped>
.workload {
  display: grid;
  gap: var(--raavi-space-3);
  max-inline-size: 100%;
}
.tools {
  display: flex;
  flex-wrap: wrap;
  gap: var(--raavi-space-2);
  align-items: center;
}
.range input {
  font: inherit;
  padding: var(--raavi-space-1);
  border: 1px solid var(--raavi-border);
  border-radius: var(--raavi-radius-sm);
}
.legend {
  margin: 0;
  font-size: 0.85rem;
}
.muted {
  color: var(--raavi-text-muted);
}
.scroll {
  overflow-x: auto;
}
.grid {
  border-collapse: collapse;
  font-size: 0.85rem;
  min-inline-size: 100%;
}
.grid th,
.grid td {
  border: 1px solid var(--raavi-border);
  padding: var(--raavi-space-2);
  vertical-align: top;
  text-align: start;
}
.person {
  font-weight: 600;
  white-space: nowrap;
}
.cell {
  cursor: pointer;
  min-inline-size: 5.5rem;
}
.cell.alloc {
  background: color-mix(in srgb, var(--raavi-primary) 12%, transparent);
}
.cell.overload {
  background: color-mix(in srgb, var(--raavi-danger) 18%, transparent);
}
.actual-line,
.cap-line {
  display: block;
  font-size: 0.75rem;
}
.flag {
  display: block;
  color: var(--raavi-danger);
  font-size: 0.75rem;
  font-weight: 500;
}
.panel {
  border: 1px solid var(--raavi-border);
  border-radius: var(--raavi-radius-sm);
  padding: var(--raavi-space-3);
}
.panel h2 {
  margin: 0 0 var(--raavi-space-2);
  font-size: 1rem;
}
.contrib {
  list-style: none;
  margin: 0;
  padding: 0;
  display: grid;
  gap: var(--raavi-space-1);
}
.contrib li {
  display: flex;
  justify-content: space-between;
  gap: var(--raavi-space-2);
}
.sr {
  clip: rect(0 0 0 0);
  position: absolute;
  overflow: hidden;
  inline-size: 1px;
  block-size: 1px;
}
</style>