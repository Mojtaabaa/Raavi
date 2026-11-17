<script setup lang="ts">
import { ref, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import { useToast } from 'primevue/usetoast'
import Button from 'primevue/button'
import Dialog from 'primevue/dialog'
import Checkbox from 'primevue/checkbox'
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
        <pre class="result-text">{{ result }}</pre>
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
</style>
