<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import { useToast } from 'primevue/usetoast'
import Button from 'primevue/button'
import Dialog from 'primevue/dialog'
import Checkbox from 'primevue/checkbox'
import { marked } from 'marked'
import { errorMessage } from '@/core/api/errors'
import { aiPromptApi, type AiPrompt } from '@/core/api/ai-prompts'

const props = defineProps<{
  prompt: AiPrompt | null
  selection: string | null
  pageId: string | null
}>()

const emit = defineEmits<{
  close: []
  apply: [text: string]
}>()

const { t, te } = useI18n()
const toast = useToast()

const open = ref(false)
const consent = ref(false)
const streaming = ref(false)
const result = ref('')
const done = ref(false)
const error = ref('')
const applyConfirmVisible = ref(false)

watch(
  () => props.prompt,
  (p) => {
    if (p) {
      open.value = true
      consent.value = false
      result.value = ''
      done.value = false
      error.value = ''
      streaming.value = false
    } else {
      open.value = false
    }
  },
)

async function run() {
  if (!props.prompt) return
  streaming.value = true
  result.value = ''
  done.value = false
  error.value = ''

  try {
    for await (const chunk of aiPromptApi.runStream(props.prompt.id, {
      selection: props.selection ?? undefined,
      pageId: props.pageId ?? undefined,
      confirmed: true,
    })) {
      result.value += chunk
    }
    done.value = true
  } catch (e) {
    error.value = errorMessage(e, t, te)
    toast.add({ severity: 'error', summary: error.value, life: 5000 })
  } finally {
    streaming.value = false
  }
}

function apply() {
  if (props.prompt?.requiresApplyConfirmation) {
    applyConfirmVisible.value = true
    return
  }
  doApply()
}

function doApply() {
  emit('apply', result.value)
  open.value = false
  applyConfirmVisible.value = false
}

function copyResult() {
  void navigator.clipboard.writeText(result.value)
  toast.add({ severity: 'info', summary: t('common.copied'), life: 1500 })
}

function onClose() {
  emit('close')
}

const isMarkdown = computed(() =>
  props.prompt?.outputType === 'TextGeneration' || props.prompt?.outputType === 'ContentGeneration',
)

const renderedHtml = computed(() => {
  if (!isMarkdown.value || !result.value) return ''
  return marked.parse(result.value, { async: false }) as string
})
</script>

<template>
  <Dialog
    v-model:visible="applyConfirmVisible"
    modal
    :header="t('aiPrompts.run.applyConfirmTitle')"
    :style="{ width: '420px' }"
  >
    <p>{{ t('aiPrompts.run.applyConfirmMessage') }}</p>
    <template #footer>
      <Button :label="t('common.cancel')" text @click="applyConfirmVisible = false" />
      <Button :label="t('aiPrompts.run.apply')" icon="pi pi-check" @click="doApply" />
    </template>
  </Dialog>

  <Dialog
    v-model:visible="open"
    modal
    :header="prompt?.name ?? ''"
    :style="{ width: '640px' }"
    @after-hide="onClose"
  >
    <div class="prompt-panel">
      <p v-if="prompt?.description" class="prompt-desc">{{ prompt.description }}</p>

      <div v-if="!streaming && !done" class="consent-row">
        <Checkbox v-model="consent" binary input-id="prompt-consent" />
        <label for="prompt-consent">{{ t('aiPrompts.run.consent') }}</label>
      </div>

      <div v-if="result" class="result-box">
        <!-- Markdown render for TextGeneration / ContentGeneration -->
        <div v-if="isMarkdown && done" class="result-md" v-html="renderedHtml" />
        <!-- Plain text while streaming or for Analysis -->
        <pre v-else class="result-text">{{ result }}</pre>
        <span v-if="streaming" class="cursor" aria-hidden="true">▌</span>
      </div>

      <p v-if="error" class="run-error">{{ error }}</p>
    </div>

    <template #footer>
      <Button :label="t('common.cancel')" text @click="open = false" />
      <Button
        v-if="!done"
        :label="t('aiPrompts.run.generate')"
        icon="pi pi-bolt"
        :disabled="!consent || streaming"
        :loading="streaming"
        @click="run"
      />
      <template v-if="done">
        <Button
          :label="t('aiPrompts.run.copy')"
          icon="pi pi-copy"
          text
          @click="copyResult"
        />
        <Button
          :label="t('aiPrompts.run.apply')"
          icon="pi pi-check"
          @click="apply"
        />
      </template>
    </template>
  </Dialog>
</template>

<style scoped>
.prompt-panel { display: flex; flex-direction: column; gap: 1rem; }
.prompt-desc { margin: 0; color: var(--raavi-text-muted); font-size: 0.9rem; }
.consent-row { display: flex; align-items: center; gap: 0.5rem; font-size: 0.9rem; }
.result-box { background: var(--surface-ground); border: 1px solid var(--surface-border); border-radius: 6px; padding: 1rem; min-height: 80px; max-height: 400px; overflow-y: auto; position: relative; }
.result-text { margin: 0; white-space: pre-wrap; word-break: break-word; font-family: inherit; font-size: 0.9rem; line-height: 1.6; }
.cursor { animation: blink 1s step-end infinite; color: var(--primary-color); font-size: 1rem; }
@keyframes blink { 50% { opacity: 0; } }
.run-error { color: var(--red-500); margin: 0; font-size: 0.9rem; }
.result-md { font-size: 0.9rem; line-height: 1.7; }
.result-md :deep(h1), .result-md :deep(h2), .result-md :deep(h3) { margin: 0.75rem 0 0.25rem; font-size: 1rem; font-weight: 600; }
.result-md :deep(p) { margin: 0 0 0.5rem; }
.result-md :deep(ul), .result-md :deep(ol) { margin: 0 0 0.5rem 1.25rem; padding: 0; }
.result-md :deep(li) { margin-bottom: 0.2rem; }
.result-md :deep(code) { background: var(--surface-100); border-radius: 3px; padding: 0.1rem 0.3rem; font-size: 0.85em; font-family: monospace; }
.result-md :deep(pre) { background: var(--surface-100); border-radius: 4px; padding: 0.75rem; overflow-x: auto; margin: 0.5rem 0; }
.result-md :deep(blockquote) { border-inline-start: 3px solid var(--surface-border); margin: 0.5rem 0; padding-inline-start: 0.75rem; color: var(--raavi-text-muted); }
</style>
