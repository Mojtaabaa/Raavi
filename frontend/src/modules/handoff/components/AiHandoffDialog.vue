<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import { useToast } from 'primevue/usetoast'
import Dialog from 'primevue/dialog'
import Button from 'primevue/button'
import Select from 'primevue/select'
import Textarea from 'primevue/textarea'
import Checkbox from 'primevue/checkbox'
import Message from 'primevue/message'
import type { PromptContextRequest, PromptSummary } from '@/core/api/prompts'
import { promptRunApi } from '@/core/api/prompts'
import { cachedPromptList } from '@/core/api/promptListCache'
import { errorMessage } from '@/core/api/errors'
import type { HandoffContentType } from '../services/contentPrep'
import type { HandoffProvider } from '../api/handoff'
import { handoffApi } from '../api/handoff'
import { tryExecCommandCopy } from '../services/clipboard'
import {
  buildHandoffPayload,
  beginHandoffTab,
  completeHandoffTransfer,
  copyHandoffPayload,
  ensureHandoffConfig,
  handoffPayloadText,
  resolveDefaultProvider,
  validateHandoffPayload,
} from '../services/handoffService'
import { promptFitsHandoff, resolveHandoffPromptKind } from '../services/handoffPromptFilter'

const props = withDefaults(
  defineProps<{
    visible: boolean
    /** Allowed content sources for this surface */
    modes?: HandoffContentType[]
    contentTitle?: string | null
    pageId?: string | null
    spaceKey?: string | null
    selectedText?: string | null
    /** Resolver for page / custom content */
    getContent?: (mode: HandoffContentType) => string
  }>(),
  { modes: () => ['selection', 'page', 'custom'] },
)
const emit = defineEmits<{ 'update:visible': [boolean] }>()
const { t, te } = useI18n()
const toast = useToast()

const providers = ref<HandoffProvider[]>([])
const providerId = ref<string | null>(null)
const mode = ref<HandoffContentType>('page')
const customText = ref('')
const customInstruction = ref('')
const confirmTransfer = ref(false)
const promptItems = ref<PromptSummary[]>([])
const promptId = ref<string | null>(null)
const renderedPrompt = ref<string | null>(null)
const busy = ref(false)
const copyBusy = ref(false)
const manualCopyText = ref<string | null>(null)
const preview = ref(false)

const activeProvider = computed(() => providers.value.find((p) => p.id === providerId.value) ?? null)
const contentModes = computed(() => props.modes.filter((m) => m !== 'selection' || props.selectedText?.trim()))
const modeOptions = computed(() =>
  contentModes.value.map((m) => ({ value: m, label: t(`handoff.modes.${m}`) })),
)

const rawContent = computed(() => {
  if (mode.value === 'custom') {
    if (customText.value.trim()) return customText.value
    return props.getContent?.('custom') ?? ''
  }
  return props.getContent?.(mode.value) ?? (mode.value === 'selection' ? props.selectedText ?? '' : '')
})

const finalPreview = computed(() =>
  buildHandoffPayload({
    provider: activeProvider.value ?? { id: '', name: '', displayName: '', description: null, baseUrl: '', icon: null, isEnabled: true, sortOrder: 0, isDefault: false, openMode: 'NewTab', isInstallationDefault: true },
    content: rawContent.value,
    contentType: mode.value,
    contentTitle: props.contentTitle,
    prompt: renderedPrompt.value,
    customInstruction: customInstruction.value,
  }),
)

const charCount = computed(() => [...finalPreview.value].length)
const hasSendableContent = computed(() => rawContent.value.trim().length > 0)

async function loadProviders() {
  const [list, pref] = await Promise.all([handoffApi.providers(), handoffApi.preferences().catch(() => null)])
  providers.value = list
  const d = await resolveDefaultProvider(list, pref ?? { preferredProviderId: null, lastProviderId: null })
  providerId.value = d?.id ?? list[0]?.id ?? null
  if (pref?.defaultPrompt) customInstruction.value = pref.defaultPrompt
  confirmTransfer.value = pref?.confirmBeforeTransfer ?? false
}

const promptSurface = computed(() => ({
  hasSelection: !!props.selectedText?.trim(),
  hasSection: props.modes.includes('block') && !!props.pageId,
  hasSpace: !!props.spaceKey?.trim(),
}))

async function loadPrompts() {
  const surface = promptSurface.value
  const [mine, pub] = await Promise.all([
    cachedPromptList({ scope: 'mine', take: 40, sort: 'updated' }),
    cachedPromptList({ scope: 'public', take: 40, sort: 'newest' }),
  ])
  const seen = new Set<string>()
  promptItems.value = [...mine.items, ...pub.items].filter(
    (p) =>
      !seen.has(p.id) &&
      seen.add(p.id) &&
      p.status !== 'Draft' &&
      promptFitsHandoff(p.contexts, surface),
  )
}

function promptContext(): PromptContextRequest {
  const base = { pageId: props.pageId ?? undefined, spaceKey: props.spaceKey ?? undefined }
  const bodyText = rawContent.value.trim()
  const picked = promptId.value ? promptItems.value.find((p) => p.id === promptId.value) : null
  const kind = picked
    ? resolveHandoffPromptKind(picked.contexts, promptSurface.value, mode.value, !!props.selectedText?.trim())
    : mode.value === 'selection' && props.selectedText?.trim()
      ? 'selection'
      : mode.value === 'block'
        ? 'section'
        : 'page'

  if (kind === 'selection' && props.selectedText?.trim()) {
    return { kind, ...base, selectedText: props.selectedText }
  }
  if (kind === 'section') {
    const section = (props.getContent?.('block') ?? '').trim()
    return { kind, ...base, section: section || null }
  }
  if (kind === 'space') {
    return { kind, ...base, selectedText: null }
  }
  if (kind === 'generic') {
    return { kind, ...base, text: bodyText, selectedText: null }
  }
  return { kind: 'page', ...base, selectedText: props.selectedText?.trim() || null }
}

async function onPromptChange() {
  renderedPrompt.value = null
  if (!promptId.value) return
  try {
    const r = await promptRunApi.render(promptId.value, { context: promptContext(), inputs: {} })
    renderedPrompt.value = r.text
    await promptRunApi.copied(promptId.value, null, kindLabel())
  } catch (e) {
    toast.add({ severity: 'error', summary: errorMessage(e, t, te), life: 6000 })
  }
}

function kindLabel() {
  return `handoff:${mode.value}`
}

function transferInput(provider: HandoffProvider) {
  return {
    provider,
    content: rawContent.value,
    contentType: mode.value,
    contentTitle: props.contentTitle,
    prompt: renderedPrompt.value,
    customInstruction: customInstruction.value,
  }
}

function applyTransferResult(result: Awaited<ReturnType<typeof completeHandoffTransfer>>, closeOnSuccess = true) {
  if (result.status === 'success') {
    toast.add({ severity: 'success', summary: t('handoff.success'), life: 6000 })
    if (closeOnSuccess) emit('update:visible', false)
    return
  }
  if (result.status === 'clipboard_failed') {
    manualCopyText.value = result.manualText
    toast.add({ severity: 'warn', summary: t(`handoff.errors.clipboard.${result.code}`), life: 8000 })
    return
  }
  if (result.status === 'popup_blocked') {
    toast.add({ severity: 'error', summary: t('handoff.errors.popup'), life: 6000 })
    return
  }
  if (result.status === 'too_long') {
    toast.add({ severity: 'warn', summary: t('handoff.errors.tooLong', { n: result.length, max: result.max }), life: 8000 })
    return
  }
  toast.add({ severity: 'warn', summary: t('handoff.errors.empty'), life: 5000 })
}

async function copyTextOnly() {
  manualCopyText.value = null
  const provider = activeProvider.value
  if (!provider) {
    toast.add({ severity: 'warn', summary: t('handoff.errors.noProvider'), life: 5000 })
    return
  }
  const input = transferInput(provider)
  const invalid = validateHandoffPayload(input)
  if (invalid) {
    applyTransferResult(invalid, false)
    return
  }
  copyBusy.value = true
  try {
  await ensureHandoffConfig()
  const text = handoffPayloadText(input)
  const copiedSync = tryExecCommandCopy(text)
  const result = await copyHandoffPayload(input, copiedSync)
  if (result.status === 'success') {
    toast.add({ severity: 'success', summary: t('handoff.copySuccess'), life: 5000 })
    return
  }
  applyTransferResult(result, false)
  } finally {
    copyBusy.value = false
  }
}

async function transfer() {
  manualCopyText.value = null
  const provider = activeProvider.value
  if (!provider) {
    toast.add({ severity: 'warn', summary: t('handoff.errors.noProvider'), life: 5000 })
    return
  }
  if (confirmTransfer.value && !window.confirm(t('handoff.confirmBody'))) return
  const input = transferInput(provider)
  const invalid = validateHandoffPayload(input)
  if (invalid) {
    applyTransferResult(invalid, false)
    return
  }
  busy.value = true
  try {
    await ensureHandoffConfig()
    const text = handoffPayloadText(input)
    const copiedSync = tryExecCommandCopy(text)
    const tab = beginHandoffTab(provider)
    const result = await completeHandoffTransfer(input, tab, { copiedSync })
    applyTransferResult(result, true)
  } finally {
    busy.value = false
  }
}

watch(
  () => props.visible,
  (open) => {
    if (!open) return
    manualCopyText.value = null
    mode.value = (() => {
      if (props.selectedText?.trim() && props.modes.includes('selection')) return 'selection' as HandoffContentType
      if (props.modes.includes('block') && props.getContent?.('block')?.trim()) return 'block'
      if (props.modes.includes('slide') && props.getContent?.('slide')?.trim()) return 'slide'
      if (props.modes.includes('page')) return 'page'
      return 'custom'
    })()
    if (mode.value === 'custom' && props.getContent) {
      const seed = props.getContent('custom')
      customText.value = seed.trim() ? seed : ''
    } else {
      customText.value = ''
    }
    void loadProviders()
    void loadPrompts()
    void ensureHandoffConfig()
  },
)
watch(promptId, () => void onPromptChange())
watch(mode, () => {
  renderedPrompt.value = null
  if (promptId.value) void onPromptChange()
})
</script>

<template>
  <Dialog
    :visible="visible"
    modal
    :header="t('handoff.dialogTitle')"
    :style="{ inlineSize: 'min(36rem, 96vw)' }"
    data-testid="ai-handoff-dialog"
    @update:visible="emit('update:visible', $event)"
  >
    <p class="muted">{{ t('handoff.privacy') }}</p>
    <Message v-if="!hasSendableContent" severity="warn" :closable="false" class="handoff-empty">
      {{ t('handoff.errors.empty') }}
    </Message>
    <label>{{ t('handoff.provider') }}
      <Select v-model="providerId" :options="providers" option-label="displayName" option-value="id" class="w-full" />
    </label>
    <label v-if="modeOptions.length > 1">{{ t('handoff.contentMode') }}
      <Select v-model="mode" :options="modeOptions" option-label="label" option-value="value" class="w-full" />
    </label>
    <label v-if="mode === 'custom'">{{ t('handoff.customText') }}
      <Textarea v-model="customText" rows="6" class="w-full" auto-resize />
    </label>
    <label>{{ t('handoff.promptPick') }}
      <Select v-model="promptId" :options="promptItems" option-label="title" option-value="id" show-clear :placeholder="t('handoff.promptOptional')" class="w-full" />
      <span class="muted">{{ t('handoff.promptPickHelp') }}</span>
    </label>
    <label>{{ t('handoff.customInstruction') }}
      <Textarea v-model="customInstruction" rows="3" class="w-full" auto-resize />
    </label>
    <div class="row">
      <Checkbox v-model="preview" input-id="ho-preview" binary />
      <label for="ho-preview">{{ t('handoff.preview') }}</label>
      <span class="muted">{{ t('handoff.charCount', { n: charCount }) }}</span>
    </div>
    <Textarea v-if="preview" :model-value="finalPreview" rows="8" class="w-full preview" readonly dir="auto" />
    <Message v-if="manualCopyText" severity="warn" :closable="false">
      {{ t('handoff.manualCopy') }}
      <Textarea :model-value="manualCopyText" rows="6" class="w-full" readonly dir="auto" />
    </Message>
    <template #footer>
      <div class="handoff-footer">
        <Button text :label="t('common.cancel')" @click="emit('update:visible', false)" />
        <div class="handoff-footer__actions">
          <Button
            :label="t('handoff.copyText')"
            icon="pi pi-copy"
            severity="secondary"
            outlined
            :loading="copyBusy"
            :disabled="busy || !hasSendableContent"
            data-testid="handoff-copy-text"
            @click="copyTextOnly"
          />
          <Button
            :label="t('handoff.transfer')"
            icon="pi pi-external-link"
            :loading="busy"
            :disabled="copyBusy || !hasSendableContent"
            data-testid="handoff-transfer"
            @click="transfer"
          />
        </div>
      </div>
    </template>
  </Dialog>
</template>

<style scoped>
.muted { color: var(--raavi-text-muted); font-size: 0.9rem; margin: 0 0 var(--raavi-space-2); }
label { display: grid; gap: 0.35rem; margin-block-end: var(--raavi-space-2); }
.w-full { inline-size: 100%; }
.row { display: flex; align-items: center; gap: var(--raavi-space-2); flex-wrap: wrap; margin-block-end: var(--raavi-space-2); }
.preview { font-family: ui-monospace, monospace; font-size: 0.85rem; }
.handoff-empty { margin-block-end: var(--raavi-space-2); }
.handoff-footer {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  justify-content: space-between;
  gap: var(--raavi-space-2);
  inline-size: 100%;
}
.handoff-footer__actions {
  display: flex;
  flex-wrap: wrap;
  gap: var(--raavi-space-2);
  margin-inline-start: auto;
}
</style>