<script setup lang="ts">
import { computed, onMounted, ref, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import Button from 'primevue/button'
import Checkbox from 'primevue/checkbox'
import InputNumber from 'primevue/inputnumber'
import Select from 'primevue/select'
import Tag from 'primevue/tag'
import CalendarDateInput from '@/app/CalendarDateInput.vue'
import { tasksApi, type TaskRecurrence, type TaskRecurrenceInstance } from '@/core/api/tasks'
import { errorMessage } from '@/core/api/errors'
import { useToast } from 'primevue/usetoast'

const props = defineProps<{
  taskId: string
  canEdit: boolean
  dueDate: string | null
  startDate: string | null
}>()

const { t, te } = useI18n()
const toast = useToast()
const loading = ref(false)
const saving = ref(false)
const enabled = ref(false)
const dueOffsetDays = ref(0)
const anchorDate = ref('')
const frequency = ref('Weekly')
const interval = ref(1)
const weekDays = ref(0)
const until = ref('')
const count = ref<number | null>(null)
const instances = ref<TaskRecurrenceInstance[]>([])

const frequencies = computed(() => [
  { value: 'Daily', label: t('calendar.freq.Daily') },
  { value: 'Weekly', label: t('calendar.freq.Weekly') },
  { value: 'Monthly', label: t('calendar.freq.Monthly') },
  { value: 'Yearly', label: t('calendar.freq.Yearly') },
])

const weekdayLabels = computed(() => [
  t('tasks.recurrenceWeekday0'),
  t('tasks.recurrenceWeekday1'),
  t('tasks.recurrenceWeekday2'),
  t('tasks.recurrenceWeekday3'),
  t('tasks.recurrenceWeekday4'),
  t('tasks.recurrenceWeekday5'),
  t('tasks.recurrenceWeekday6'),
])

function toggleWeekday(i: number) {
  const bit = 1 << i
  weekDays.value = (weekDays.value & bit) !== 0 ? weekDays.value & ~bit : weekDays.value | bit
}

function isWeekday(i: number) {
  return (weekDays.value & (1 << i)) !== 0
}

async function load() {
  loading.value = true
  try {
    const row = await tasksApi.recurrence(props.taskId)
    if (row) {
      enabled.value = row.active
      dueOffsetDays.value = row.dueOffsetDays
      anchorDate.value = row.anchorDate
      frequency.value = row.frequency
      interval.value = row.interval
      weekDays.value = row.weekDays
      until.value = row.until ?? ''
      count.value = row.count
    } else {
      enabled.value = false
      anchorDate.value = props.dueDate ?? props.startDate ?? ''
      frequency.value = 'Weekly'
      interval.value = 1
      weekDays.value = 0
      until.value = ''
      count.value = null
      dueOffsetDays.value = 0
    }

    instances.value = await tasksApi.recurrenceInstances(props.taskId)
  } catch (e) {
    toast.add({ severity: 'error', summary: errorMessage(e, t, te), life: 5000 })
  } finally {
    loading.value = false
  }
}

async function save() {
  if (!props.canEdit) return
  saving.value = true
  try {
    if (!enabled.value) {
      await tasksApi.removeRecurrence(props.taskId)
      toast.add({ severity: 'success', summary: t('tasks.recurrenceStopped'), life: 2500 })
    } else {
      const saved = await tasksApi.upsertRecurrence(props.taskId, {
        active: true,
        anchorDate: anchorDate.value || props.dueDate || props.startDate || undefined,
        dueOffsetDays: dueOffsetDays.value,
        frequency: frequency.value,
        interval: interval.value,
        weekDays: frequency.value === 'Weekly' ? weekDays.value : 0,
        calendar: 'Gregorian',
        until: until.value || undefined,
        count: count.value ?? undefined,
      })
      enabled.value = saved.active
      anchorDate.value = saved.anchorDate
      toast.add({ severity: 'success', summary: t('tasks.recurrenceSaved'), life: 2500 })
    }

    instances.value = await tasksApi.recurrenceInstances(props.taskId)
  } catch (e) {
    toast.add({ severity: 'error', summary: errorMessage(e, t, te), life: 5000 })
  } finally {
    saving.value = false
  }
}

watch(() => props.taskId, load)
onMounted(load)
</script>

<template>
  <fieldset class="recurrence" data-testid="task-recurrence">
    <legend>{{ t('tasks.recurrence') }}</legend>
    <p v-if="loading" class="muted">{{ t('common.loading') }}</p>
    <template v-else>
      <p class="hint muted">{{ t('tasks.recurrenceHint') }}</p>
      <label class="chk">
        <Checkbox v-model="enabled" binary :disabled="!canEdit" input-id="task-recurrence-on" />
        {{ t('tasks.recurrenceEnabled') }}
      </label>
      <template v-if="enabled">
        <label for="task-rec-anchor">{{ t('tasks.recurrenceAnchor') }}</label>
        <CalendarDateInput id="task-rec-anchor" v-model="anchorDate" :disabled="!canEdit" />
        <label for="task-rec-offset">{{ t('tasks.recurrenceDueOffset') }}</label>
        <InputNumber id="task-rec-offset" v-model="dueOffsetDays" :min="0" :max="366" :disabled="!canEdit" />
        <label for="task-rec-freq">{{ t('calendar.repeat') }}</label>
        <Select id="task-rec-freq" v-model="frequency" :options="frequencies" option-label="label" option-value="value" :disabled="!canEdit" />
        <label for="task-rec-interval">{{ t('calendar.every') }}</label>
        <InputNumber id="task-rec-interval" v-model="interval" :min="1" :max="99" :disabled="!canEdit" />
        <div v-if="frequency === 'Weekly'" class="days">
          <span class="muted">{{ t('calendar.onDays') }}</span>
          <label v-for="(name, i) in weekdayLabels" :key="i" class="chk">
            <Checkbox :model-value="isWeekday(i)" binary :disabled="!canEdit" @update:model-value="toggleWeekday(i)" />
            {{ name }}
          </label>
        </div>
        <label for="task-rec-until">{{ t('calendar.endsRule') }}</label>
        <CalendarDateInput id="task-rec-until" v-model="until" :disabled="!canEdit" />
      </template>
      <div class="row">
        <Button
          v-if="canEdit"
          type="button"
          size="small"
          :label="t('common.save')"
          :loading="saving"
          data-testid="task-save-recurrence"
          @click="save"
        />
      </div>
      <ul v-if="instances.length" class="instances" data-testid="task-recurrence-instances">
        <li v-for="ins in instances" :key="ins.taskId" class="muted">
          {{ ins.occurrence }}<span v-if="ins.dueDate"> → {{ ins.dueDate }}</span>
          <Tag v-if="ins.status === 'Done'" :value="t('tasks.filterDone')" />
        </li>
      </ul>
    </template>
  </fieldset>
</template>

<style scoped>
.recurrence { border: 0; padding: 0; margin: var(--raavi-space-3) 0 0; display: grid; gap: var(--raavi-space-2); }
legend { font-weight: 600; }
.hint, .muted { margin: 0; font-size: 0.9rem; color: var(--raavi-text-muted); }
.chk { display: inline-flex; gap: var(--raavi-space-1); align-items: center; }
.days { display: flex; flex-wrap: wrap; gap: var(--raavi-space-2); align-items: center; }
.row { display: flex; gap: var(--raavi-space-2); flex-wrap: wrap; }
.instances { margin: 0; padding: 0; list-style: none; display: grid; gap: var(--raavi-space-1); }
</style>