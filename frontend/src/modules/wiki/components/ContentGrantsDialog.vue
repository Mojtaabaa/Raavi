<script setup lang="ts">
import { ref, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import { useToast } from 'primevue/usetoast'
import Dialog from 'primevue/dialog'
import Button from 'primevue/button'
import { wikiApi, type Grant } from '@/core/api/wiki'
import { errorMessage } from '@/core/api/errors'
import GrantMatrix from './GrantMatrix.vue'

/** Page-level allow/deny grants (Edit, Comment) on top of space permissions (ADR-012). */
const props = defineProps<{ contentId: string; visible: boolean }>()
const emit = defineEmits<{ 'update:visible': [v: boolean]; saved: [] }>()
const { t, te } = useI18n()
const toast = useToast()

const grants = ref<Grant[]>([])
const loaded = ref(false)
const saving = ref(false)
const actions = ['Edit', 'Comment'] as const

watch(
  () => props.visible,
  async (open) => {
    if (!open) return
    loaded.value = false
    try {
      grants.value = [...(await wikiApi.contentGrants(props.contentId)).grants]
    } catch (e) {
      toast.add({ severity: 'error', summary: errorMessage(e, t, te), life: 5000 })
    } finally {
      loaded.value = true
    }
  },
  { immediate: true },
)

async function save() {
  saving.value = true
  try {
    grants.value = [...(await wikiApi.saveContentGrants(props.contentId, grants.value)).grants]
    emit('saved')
    emit('update:visible', false)
    toast.add({ severity: 'success', summary: t('common.saved'), life: 2500 })
  } catch (e) {
    toast.add({ severity: 'error', summary: errorMessage(e, t, te), life: 6000 })
  } finally {
    saving.value = false
  }
}
</script>

<template>
  <Dialog
    :visible="visible"
    modal
    :header="t('wiki.contentGrants.title')"
    :style="{ inlineSize: 'min(48rem, 95vw)' }"
    @update:visible="(v) => emit('update:visible', v)"
  >
    <p class="muted">{{ t('wiki.contentGrants.help') }}</p>
    <GrantMatrix v-if="loaded" v-model="grants" :actions="[...actions]" id-prefix="cg" data-testid="content-grants-matrix" />
    <template #footer>
      <Button text :label="t('common.cancel')" @click="emit('update:visible', false)" />
      <Button :label="t('common.save')" :loading="saving" data-testid="save-content-grants" :disabled="!loaded" @click="save" />
    </template>
  </Dialog>
</template>

<style scoped>
.muted { color: var(--raavi-text-muted); font-size: 0.9rem; margin: 0 0 var(--raavi-space-3); }
</style>