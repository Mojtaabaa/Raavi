<script setup lang="ts">
import { onMounted, ref, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import { useToast } from 'primevue/usetoast'
import { RouterLink } from 'vue-router'
import Button from 'primevue/button'
import InputText from 'primevue/inputtext'
import Textarea from 'primevue/textarea'
import Tag from 'primevue/tag'
import CalendarDateInput from '@/app/CalendarDateInput.vue'
import { aiApi } from '@/core/api/ai'
import { calendarApi } from '@/core/api/calendar'
import type { Task } from '@/core/api/tasks'
import { errorMessage } from '@/core/api/errors'

const props = defineProps<{ eventId: string; canEdit: boolean; spaceKey: string | null }>()

const { t, te } = useI18n()
const toast = useToast()
const items = ref<Task[]>([])
const loading = ref(true)
const busy = ref(false)
const title = ref('')
const notes = ref('')
const dueDate = ref('')
const aiOn = ref(false)
const extractBusy = ref(false)

async function load() {
  loading.value = true
  try {
    items.value = await calendarApi.meetingTasks(props.eventId)
  } catch (e) {
    toast.add({ severity: 'error', summary: errorMessage(e, t, te), life: 5000 })
    items.value = []
  } finally {
    loading.value = false
  }
}

watch(() => props.eventId, load)
onMounted(async () => {
  try {
    aiOn.value = (await aiApi.status()).available
  } catch {
    aiOn.value = false
  }
  await load()
})

async function extractAi() {
  if (!props.spaceKey) return
  extractBusy.value = true
  try {
    const res = await aiApi.taskExtractFromMeeting(props.eventId, { confirmed: true, spaceKey: props.spaceKey })
    await load()
    toast.add({
      severity: 'success',
      summary: t('calendar.meetingActions.aiExtracted', { n: res.createdTaskIds.length }),
      life: 4000,
    })
  } catch (e) {
    toast.add({ severity: 'error', summary: errorMessage(e, t, te), life: 6000 })
  } finally {
    extractBusy.value = false
  }
}

async function add() {
  if (!title.value.trim()) return
  busy.value = true
  try {
    await calendarApi.captureMeetingTask(props.eventId, {
      title: title.value.trim(),
      notes: notes.value.trim() || null,
      dueDate: dueDate.value || null,
      assigneeId: null,
    })
    title.value = ''
    notes.value = ''
    dueDate.value = ''
    await load()
    toast.add({ severity: 'success', summary: t('calendar.meetingActions.added'), life: 2500 })
  } catch (e) {
    toast.add({ severity: 'error', summary: errorMessage(e, t, te), life: 6000 })
  } finally {
    busy.value = false
  }
}
</script>

<template>
  <fieldset class="meeting-actions" data-testid="meeting-actions">
    <legend>{{ t('calendar.meetingActions.title') }}</legend>
    <p class="muted hint">{{ t('calendar.meetingActions.hint') }}</p>
    <p v-if="loading" class="muted">{{ t('common.loading') }}</p>
    <ul v-else-if="items.length" class="list">
      <li v-for="task in items" :key="task.id" class="row">
        <RouterLink
          v-if="spaceKey"
          :to="{ name: 'space-tasks', params: { key: spaceKey }, query: { task: task.id } }"
        >{{ task.title }}</RouterLink>
        <span v-else>{{ task.title }}</span>
        <Tag :severity="task.status === 'Done' ? 'success' : 'info'" :value="task.status === 'Done' ? t('tasks.filterDone') : t('tasks.filterOpen')" />
      </li>
    </ul>
    <p v-else class="muted">{{ t('calendar.meetingActions.empty') }}</p>
    <Button
      v-if="canEdit && aiOn && spaceKey"
      type="button"
      size="small"
      icon="pi pi-sparkles"
      :loading="extractBusy"
      :label="t('calendar.meetingActions.extractAi')"
      data-testid="meeting-actions-ai"
      @click="extractAi"
    />
    <form v-if="canEdit" class="add" @submit.prevent="add">
      <InputText v-model="title" :placeholder="t('calendar.meetingActions.titlePlaceholder')" maxlength="300" data-testid="meeting-action-title" />
      <Textarea v-model="notes" rows="2" :placeholder="t('calendar.meetingActions.notesPlaceholder')" auto-resize />
      <CalendarDateInput v-model="dueDate" :placeholder="t('calendar.meetingActions.duePlaceholder')" />
      <Button type="submit" size="small" icon="pi pi-plus" :loading="busy" :disabled="!title.trim()" :label="t('calendar.meetingActions.add')" data-testid="meeting-action-add" />
    </form>
  </fieldset>
</template>

<style scoped>
.meeting-actions { display: grid; gap: var(--raavi-space-2); border: 0; padding: 0; margin: 0; }
legend { font-weight: 600; }
.hint { margin: 0; font-size: 0.9rem; }
.list { list-style: none; margin: 0; padding: 0; display: grid; gap: var(--raavi-space-1); }
.row { display: flex; flex-wrap: wrap; gap: var(--raavi-space-2); align-items: center; }
.muted { color: var(--raavi-text-muted); }
.add { display: grid; gap: var(--raavi-space-2); margin-block-start: var(--raavi-space-2); }
</style>