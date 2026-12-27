<script setup lang="ts">
import { onMounted, ref, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import { useToast } from 'primevue/usetoast'
import Button from 'primevue/button'
import Dialog from 'primevue/dialog'
import InputText from 'primevue/inputtext'
import Textarea from 'primevue/textarea'
import { aiApi, type TaskAiDraft } from '@/core/api/ai'
import { tasksApi } from '@/core/api/tasks'
import { errorMessage } from '@/core/api/errors'

const visible = defineModel<boolean>('visible', { required: true })
const props = defineProps<{
  spaceKey: string
  contentId: string
  pageId?: string | null
  presetTitle?: string | null
  presetNotes?: string | null
  selection?: string | null
}>()
const emit = defineEmits<{ created: [] }>()

const { t, te } = useI18n()
const toast = useToast()
const title = ref('')
const notes = ref('')
const busy = ref(false)
const aiOn = ref(false)
const aiDraft = ref<TaskAiDraft | null>(null)

onMounted(async () => {
  try {
    aiOn.value = (await aiApi.status()).available
  } catch {
    aiOn.value = false
  }
})

watch(
  () => [visible.value, props.presetTitle, props.presetNotes] as const,
  ([open]) => {
    if (!open) return
    title.value = props.presetTitle?.slice(0, 500) ?? ''
    notes.value = props.presetNotes ?? ''
  },
)

async function suggestAi() {
  if (!props.pageId) return
  busy.value = true
  aiDraft.value = null
  try {
    const res = await aiApi.taskExtractFromPage(props.pageId, {
      selection: props.selection ?? props.presetNotes ?? props.presetTitle,
      confirmed: false,
      spaceKey: props.spaceKey,
    })
    aiDraft.value = res.draft
    title.value = res.draft.title
    notes.value = res.draft.notes ?? ''
  } catch (e) {
    toast.add({ severity: 'error', summary: errorMessage(e, t, te), life: 6000 })
  } finally {
    busy.value = false
  }
}

async function submit() {
  if (!title.value.trim()) return
  busy.value = true
  try {
    await tasksApi.create(props.spaceKey, {
      title: title.value.trim(),
      notes: notes.value.trim() || null,
      assigneeId: null,
      dueDate: null,
      contentId: props.contentId,
      priority: 'Normal',
      assignees: [],
    })
    visible.value = false
    emit('created')
    toast.add({ severity: 'success', summary: t('tasks.pagePanel.created'), life: 2500 })
  } catch (e) {
    toast.add({ severity: 'error', summary: errorMessage(e, t, te), life: 6000 })
  } finally {
    busy.value = false
  }
}
</script>

<template>
  <Dialog v-model:visible="visible" modal :header="t('tasks.pagePanel.create')" class="quick-task-dialog" data-testid="page-task-create-dialog">
    <form class="form" @submit.prevent="submit">
      <label :for="`page-task-title-${contentId}`">{{ t('tasks.title') }}
        <InputText :id="`page-task-title-${contentId}`" v-model="title" class="w-full" required maxlength="500" data-testid="page-task-title" />
      </label>
      <label :for="`page-task-notes-${contentId}`">{{ t('tasks.notes') }}
        <Textarea :id="`page-task-notes-${contentId}`" v-model="notes" rows="4" class="w-full" auto-resize />
      </label>
    </form>
    <template #footer>
      <Button v-if="aiOn && props.pageId" text icon="pi pi-sparkles" :label="t('tasks.ai.extractSuggest')" :loading="busy" data-testid="page-task-ai-suggest" @click="suggestAi" />
      <Button text :label="t('common.cancel')" @click="visible = false" />
      <Button :label="t('tasks.pagePanel.create')" :loading="busy" :disabled="!title.trim()" data-testid="page-task-create-submit" @click="submit" />
    </template>
  </Dialog>
</template>

<style scoped>
.form { display: grid; gap: var(--raavi-space-3); }
.form label { display: grid; gap: var(--raavi-space-1); }
.w-full { inline-size: 100%; }
</style>