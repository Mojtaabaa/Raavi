<script setup lang="ts">
import { ref } from 'vue'
import { useI18n } from 'vue-i18n'
import Dialog from 'primevue/dialog'
import Button from 'primevue/button'
import CommentComposer from '@/modules/wiki/comments/CommentComposer.vue'
import type { RaaviDoc } from '@/core/api/wiki'
import type { Task } from '@/core/api/tasks'
import { tasksApi } from '@/core/api/tasks'

const props = defineProps<{ task: Task | null }>()
const emit = defineEmits<{ completed: [Task]; fail: [unknown]; cancel: [] }>()

const visible = defineModel<boolean>('visible', { required: true })
const { t } = useI18n()
const busy = ref(false)
const composer = ref<InstanceType<typeof CommentComposer> | null>(null)

async function submit(doc: RaaviDoc) {
  if (!props.task || busy.value) return
  busy.value = true
  try {
    const updated = await tasksApi.complete(props.task.id, doc)
    composer.value?.clear()
    visible.value = false
    emit('completed', updated)
  } catch (e) {
    emit('fail', e)
  } finally {
    busy.value = false
  }
}

function onHide() {
  if (!busy.value) emit('cancel')
}
</script>

<template>
  <Dialog
    v-model:visible="visible"
    modal
    :header="t('tasks.completeDialogTitle')"
    data-testid="task-complete-dialog"
    :style="{ inlineSize: 'min(34rem, 96vw)' }"
    @hide="onHide"
  >
    <p class="intro muted">{{ t('tasks.completeCommentRequired') }}</p>
    <p v-if="task" class="task-title" dir="auto"><strong>{{ task.displayNumber }}</strong> — {{ task.title }}</p>
    <CommentComposer
      ref="composer"
      :busy="busy"
      :submit-label="t('tasks.markDone')"
      :label="t('tasks.completeCommentLabel')"
      cancellable
      @submit="submit"
      @cancel="visible = false"
    />
    <template #footer>
      <Button type="button" text :label="t('common.cancel')" @click="visible = false" />
    </template>
  </Dialog>
</template>

<style scoped>
.intro {
  margin: 0 0 var(--raavi-space-2);
}
.task-title {
  margin: 0 0 var(--raavi-space-3);
  overflow-wrap: anywhere;
}
</style>