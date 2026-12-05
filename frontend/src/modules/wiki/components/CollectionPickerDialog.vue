<script setup lang="ts">
import { ref, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import { useToast } from 'primevue/usetoast'
import Dialog from 'primevue/dialog'
import Button from 'primevue/button'
import { collectionsApi, type CollectionSummary } from '@/core/api/collections'
import { errorMessage } from '@/core/api/errors'

const visible = defineModel<boolean>('visible', { required: true })
const props = defineProps<{
  kind: 'page' | 'whiteboard'
  targetId: string
}>()

const { t, te } = useI18n()
const toast = useToast()
const busy = ref(false)
const choices = ref<CollectionSummary[]>([])

watch(visible, async (open) => {
  if (!open) return
  busy.value = true
  choices.value = []
  try {
    choices.value = await collectionsApi.list()
  } catch (e) {
    visible.value = false
    toast.add({ severity: 'error', summary: errorMessage(e, t, te), life: 6000 })
  } finally {
    busy.value = false
  }
})

async function addTo(colId: string) {
  if (busy.value) return
  busy.value = true
  try {
    await collectionsApi.addItem(colId, props.kind, props.targetId)
    visible.value = false
    toast.add({ severity: 'success', summary: t('collections.added'), life: 3000 })
  } catch (e) {
    toast.add({ severity: 'error', summary: errorMessage(e, t, te), life: 6000 })
  } finally {
    busy.value = false
  }
}
</script>

<template>
  <Dialog
    v-model:visible="visible"
    modal
    :header="kind === 'whiteboard' ? t('collections.pickWhiteboardTitle') : t('collections.pickTitle')"
    :style="{ width: 'min(24rem, 92vw)' }"
  >
    <p v-if="busy && !choices.length" class="muted">{{ t('common.loading') }}</p>
    <template v-else-if="!choices.length">
      <p class="muted">{{ t('collections.empty') }}</p>
      <Button as="router-link" :to="{ name: 'collections' }" :label="t('collections.manage')" size="small" />
    </template>
    <div v-else class="pick-list">
      <Button
        v-for="c in choices"
        :key="c.id"
        :label="c.name"
        text
        class="pick-btn"
        :disabled="busy"
        @click="addTo(c.id)"
      />
    </div>
  </Dialog>
</template>

<style scoped>
.pick-list {
  display: grid;
  gap: var(--raavi-space-1);
}
.pick-btn {
  justify-content: flex-start;
}
.muted {
  color: var(--raavi-text-muted);
}
</style>