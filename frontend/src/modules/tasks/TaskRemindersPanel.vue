<script setup lang="ts">
import { onMounted, ref, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import Button from 'primevue/button'
import Checkbox from 'primevue/checkbox'
import InputNumber from 'primevue/inputnumber'
import { tasksApi, type TaskReminderRow } from '@/core/api/tasks'
import { errorMessage } from '@/core/api/errors'
import { useToast } from 'primevue/usetoast'

const props = defineProps<{
  taskId: string
  canEdit: boolean
  dueDate: string | null
}>()

const { t, te } = useI18n()
const toast = useToast()
const reminders = ref<TaskReminderRow[]>([])
const loading = ref(false)
const saving = ref(false)

async function load() {
  loading.value = true
  try {
    reminders.value = await tasksApi.reminders(props.taskId)
  } catch (e) {
    toast.add({ severity: 'error', summary: errorMessage(e, t, te), life: 5000 })
    reminders.value = []
  } finally {
    loading.value = false
  }
}

async function save() {
  if (!props.canEdit || !props.dueDate) return
  saving.value = true
  try {
    reminders.value = await tasksApi.replaceReminders(props.taskId, reminders.value, props.dueDate)
    toast.add({ severity: 'success', summary: t('tasks.remindersSaved'), life: 2500 })
  } catch (e) {
    toast.add({ severity: 'error', summary: errorMessage(e, t, te), life: 5000 })
  } finally {
    saving.value = false
  }
}

function addRow() {
  if (reminders.value.length >= 5) return
  reminders.value.push({ minutesBefore: 60, inApp: true, email: false })
}

function dropRow(i: number) {
  reminders.value.splice(i, 1)
}

watch(() => props.taskId, load)
onMounted(load)
</script>

<template>
  <fieldset class="reminders" data-testid="task-reminders">
    <legend>{{ t('tasks.reminders') }}</legend>
    <p v-if="!dueDate" class="muted">{{ t('tasks.remindersNeedDue') }}</p>
    <p v-else-if="loading" class="muted">{{ t('common.loading') }}</p>
    <template v-else>
      <p class="hint muted">{{ t('tasks.remindersHint') }}</p>
      <div v-for="(r, i) in reminders" :key="i" class="pair">
        <label>
          <span class="sr-only">{{ t('tasks.reminderMinutes') }}</span>
          <InputNumber v-model="r.minutesBefore" :min="0" :max="43200" :disabled="!canEdit" input-id="task-reminder-minutes" />
        </label>
        <span class="muted">{{ t('tasks.reminderBeforeDue') }}</span>
        <label class="chk">
          <Checkbox v-model="r.inApp" binary :disabled="!canEdit" />
          {{ t('tasks.reminderInApp') }}
        </label>
        <label class="chk">
          <Checkbox v-model="r.email" binary :disabled="!canEdit" />
          {{ t('tasks.reminderEmail') }}
        </label>
        <Button v-if="canEdit" text size="small" type="button" severity="danger" :label="t('common.delete')" @click="dropRow(i)" />
      </div>
      <div class="row">
        <Button
          v-if="canEdit && dueDate && reminders.length < 5"
          type="button"
          text
          size="small"
          :label="t('tasks.addReminder')"
          data-testid="task-add-reminder"
          @click="addRow"
        />
        <Button
          v-if="canEdit && dueDate"
          type="button"
          size="small"
          :label="t('tasks.saveReminders')"
          :loading="saving"
          data-testid="task-save-reminders"
          @click="save"
        />
      </div>
    </template>
  </fieldset>
</template>

<style scoped>
.reminders { border: 0; padding: 0; margin: var(--raavi-space-3) 0 0; display: grid; gap: var(--raavi-space-2); }
legend { font-weight: 600; }
.hint, .muted { margin: 0; font-size: 0.9rem; color: var(--raavi-text-muted); }
.pair { display: flex; flex-wrap: wrap; gap: var(--raavi-space-2); align-items: center; }
.chk { display: inline-flex; gap: var(--raavi-space-1); align-items: center; }
.row { display: flex; gap: var(--raavi-space-2); flex-wrap: wrap; align-items: center; }
.sr-only { position: absolute; inline-size: 1px; block-size: 1px; padding: 0; margin: -1px; overflow: hidden; clip: rect(0, 0, 0, 0); border: 0; }
</style>