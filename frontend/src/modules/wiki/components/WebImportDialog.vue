<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import { useToast } from 'primevue/usetoast'
import Dialog from 'primevue/dialog'
import InputText from 'primevue/inputtext'
import Button from 'primevue/button'
import Checkbox from 'primevue/checkbox'
import Message from 'primevue/message'
import { wikiApi, type RaaviDoc, type WebImportPreview } from '@/core/api/wiki'
import { ApiError } from '@/core/api/http'
import { errorMessage } from '@/core/api/errors'
import RaaviEditor from '@/modules/editor/components/RaaviEditor.vue'

const props = defineProps<{ spaceKey: string; parentId?: string | null; visible: boolean; initialUrl?: string | null }>()
const emit = defineEmits<{ (e: 'update:visible', v: boolean): void; (e: 'created', pageId: string): void }>()

const { t, te } = useI18n()
const toast = useToast()
const url = ref('')
const loading = ref(false)
const preview = ref<WebImportPreview | null>(null)
const title = ref('')
const body = ref<RaaviDoc | null>(null)
const editorKey = ref(0)
const labels = ref('')
const aiOps = ref({
  summarize: false,
  translateFa: false,
  translateEn: false,
  keyPoints: false,
  suggestLabels: false,
  cleanup: false,
})

const sourceLabel = computed(() => preview.value?.source.finalUrl ?? '')

function close() {
  emit('update:visible', false)
}

watch(
  () => props.visible,
  (open) => {
    if (open && props.initialUrl?.trim()) {
      url.value = props.initialUrl.trim()
      void fetchPreview()
    }
  },
)

async function fetchPreview() {
  const u = url.value.trim()
  if (!u) return
  loading.value = true
  preview.value = null
  try {
    const r = await wikiApi.webImportPreview(props.spaceKey, { url: u }, props.parentId ?? null)
    preview.value = r
    title.value = r.title
    body.value = r.body as RaaviDoc
    editorKey.value++
    if (r.warnings.length) {
      toast.add({ severity: 'warn', summary: t('wiki.draft.webImport.warnings'), life: 4000 })
    }
  } catch (e) {
    toast.add({ severity: 'error', summary: errorMessage(e, t, te), life: 5000 })
  } finally {
    loading.value = false
  }
}

async function runAi() {
  if (!preview.value) return
  const operations: string[] = []
  if (aiOps.value.summarize) operations.push('summarize')
  if (aiOps.value.translateFa) operations.push('translate_fa')
  if (aiOps.value.translateEn) operations.push('translate_en')
  if (aiOps.value.keyPoints) operations.push('key_points')
  if (aiOps.value.suggestLabels) operations.push('suggest_labels')
  if (aiOps.value.cleanup) operations.push('cleanup')
  if (!operations.length) return
  loading.value = true
  try {
    const r = await wikiApi.webImportAi(props.spaceKey, preview.value.previewId, preview.value.revision, operations)
    preview.value = { ...preview.value, revision: r.revision, title: r.title, body: r.body as RaaviDoc }
    title.value = r.title
    body.value = r.body as RaaviDoc
  editorKey.value++
    if (r.suggestedLabels?.length) labels.value = r.suggestedLabels.join(', ')
  } catch (e) {
    toast.add({ severity: 'error', summary: errorMessage(e, t, te), life: 5000 })
  } finally {
    loading.value = false
  }
}

async function commit() {
  if (!preview.value || !body.value) return
  loading.value = true
  try {
    const page = await wikiApi.webImportCommit(props.spaceKey, {
      previewId: preview.value.previewId,
      revision: preview.value.revision,
      title: title.value.trim(),
      body: body.value,
      parentId: props.parentId ?? null,
      labels: labels.value
        .split(',')
        .map((x) => x.trim())
        .filter(Boolean),
      idempotencyKey: preview.value.previewId,
    })
    toast.add({ severity: 'success', summary: t('wiki.draft.webImport.created'), life: 3000 })
    emit('created', page.id)
    close()
  } catch (e) {
    toast.add({ severity: 'error', summary: errorMessage(e, t, te), life: 5000 })
  } finally {
    loading.value = false
  }
}
</script>

<template>
  <Dialog
    :visible="visible"
    modal
    class="web-import-dialog"
    :header="t('wiki.draft.webImport.title')"
    data-testid="web-import-dialog"
    @update:visible="(v: boolean) => emit('update:visible', v)"
  >
    <div v-if="!preview" class="step">
      <label for="wi-url">{{ t('wiki.draft.webImport.url') }}</label>
      <InputText id="wi-url" v-model="url" dir="ltr" class="wide" data-testid="web-import-url" />
      <Button type="button" :label="t('wiki.draft.webImport.preview')" :loading="loading" data-testid="web-import-preview" @click="fetchPreview" />
    </div>
    <div v-else class="step">
      <Message v-if="preview.lowConfidence" severity="warn" :closable="false">{{ t('wiki.draft.webImport.lowConfidence') }}</Message>
      <p class="muted" dir="ltr">{{ sourceLabel }}</p>
      <label for="wi-title">{{ t('wiki.draft.webImport.pageTitle') }}</label>
      <InputText id="wi-title" v-model="title" class="wide" data-testid="web-import-title" />
      <RaaviEditor v-if="body" :key="editorKey" v-model="body" data-testid="web-import-editor" />
      <fieldset class="ai-ops">
        <legend>{{ t('wiki.draft.webImport.aiLegend') }}</legend>
        <label><Checkbox v-model="aiOps.summarize" binary /> {{ t('wiki.draft.webImport.aiSummarize') }}</label>
        <label><Checkbox v-model="aiOps.translateFa" binary /> {{ t('wiki.draft.webImport.aiTranslateFa') }}</label>
        <label><Checkbox v-model="aiOps.translateEn" binary /> {{ t('wiki.draft.webImport.aiTranslateEn') }}</label>
        <label><Checkbox v-model="aiOps.keyPoints" binary /> {{ t('wiki.draft.webImport.aiKeyPoints') }}</label>
        <label><Checkbox v-model="aiOps.suggestLabels" binary /> {{ t('wiki.draft.webImport.aiLabels') }}</label>
        <label><Checkbox v-model="aiOps.cleanup" binary /> {{ t('wiki.draft.webImport.aiCleanup') }}</label>
        <Button type="button" :label="t('wiki.draft.webImport.runAi')" :loading="loading" outlined @click="runAi" />
      </fieldset>
      <label for="wi-labels">{{ t('wiki.draft.webImport.labels') }}</label>
      <InputText id="wi-labels" v-model="labels" class="wide" />
      <div class="actions">
        <Button type="button" :label="t('common.cancel')" severity="secondary" text @click="close" />
        <Button type="button" :label="t('wiki.draft.webImport.create')" :loading="loading" data-testid="web-import-commit" @click="commit" />
      </div>
    </div>
  </Dialog>
</template>

<style scoped>
.step { display: grid; gap: var(--raavi-space-3); }
.wide { inline-size: 100%; }
.ai-ops { display: grid; gap: var(--raavi-space-2); border: 1px solid var(--raavi-border); padding: var(--raavi-space-2); }
.actions { display: flex; justify-content: flex-end; gap: var(--raavi-space-2); }
.muted { color: var(--raavi-text-muted); font-size: var(--raavi-font-size-sm); }
</style>