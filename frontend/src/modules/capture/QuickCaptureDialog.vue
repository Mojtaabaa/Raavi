<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import { useRouter } from 'vue-router'
import Dialog from 'primevue/dialog'
import SelectButton from 'primevue/selectbutton'
import InputText from 'primevue/inputtext'
import Textarea from 'primevue/textarea'
import Button from 'primevue/button'
import Select from 'primevue/select'
import { wikiApi, type SpaceSummary } from '@/core/api/wiki'
import { useAuthStore } from '@/stores/auth'
import { useHostStore } from '@/stores/host'
import { useFeatureStore } from '@/stores/features'
import { useToast } from 'primevue/usetoast'
import { findDuplicateUrlCapture, type CaptureKind } from './quickCaptureStorage'
import { addCaptureRemote } from './captureSync'
import { listRecentPages } from '@/modules/wiki/pagePinsStorage'

const visible = defineModel<boolean>('visible', { required: true })
const emit = defineEmits<{ (e: 'saved'): void }>()

const { t } = useI18n()
const router = useRouter()
const toast = useToast()
const auth = useAuthStore()
const host = useHostStore()
const features = useFeatureStore()

const kind = ref<CaptureKind>('note')
const title = ref('')
const body = ref('')
const spaceKey = ref<string | null>(null)
const spaces = ref<SpaceSummary[]>([])
const busy = ref(false)

const spaceOptions = computed(() => [
  { key: null as string | null, name: t('capture.spaceAuto') },
  ...spaces.value.map((s) => ({ key: s.key, name: `${s.name} (${s.key})` })),
])

const showSpacePicker = computed(() => kind.value === 'task' || kind.value === 'web' || kind.value === 'note' || kind.value === 'link')

const kindOptions = computed(() => {
  const opts: { value: CaptureKind; label: string }[] = [
    { value: 'note', label: t('capture.kinds.note') },
    { value: 'link', label: t('capture.kinds.link') },
  ]
  if (features.on('Wiki')) opts.push({ value: 'web', label: t('capture.kinds.web') })
  if (features.on('Tasks')) opts.push({ value: 'task', label: t('capture.kinds.task') })
  return opts
})

const bodyLabel = computed(() => {
  if (kind.value === 'note' || kind.value === 'task') return t('capture.bodyText')
  return t('capture.bodyUrl')
})

function reset() {
  kind.value = 'note'
  title.value = ''
  body.value = ''
  spaceKey.value = listRecentPages(host.tenant?.slug, auth.me?.id)[0]?.spaceKey ?? null
}

watch(visible, (open) => {
  if (open) {
    reset()
    void wikiApi.spaces().then((list) => (spaces.value = list)).catch(() => (spaces.value = []))
  }
})

watch(kind, (k) => {
  if (k === 'web' && !title.value) title.value = t('capture.webDefaultTitle')
})

const valid = computed(() => {
  if (kind.value === 'note' || kind.value === 'task') return body.value.trim().length > 0 || title.value.trim().length > 0
  try {
    const u = new URL(body.value.trim())
    return u.protocol === 'http:' || u.protocol === 'https:'
  } catch {
    return false
  }
})

const duplicateUrl = computed(() => {
  if (kind.value !== 'link' && kind.value !== 'web') return null
  if (!valid.value) return null
  return findDuplicateUrlCapture(host.tenant?.slug, auth.me?.id, kind.value, body.value)
})

async function save() {
  if (!valid.value || busy.value) return
  busy.value = true
  try {
    const capTitle =
      title.value.trim() ||
      (kind.value === 'link' || kind.value === 'web' ? body.value.trim() : t('capture.untitled'))
    const { merged } = await addCaptureRemote(host.tenant?.slug, auth.me?.id, {
      kind: kind.value,
      title: capTitle.slice(0, 500),
      body: body.value.trim().slice(0, 8000),
      spaceKey: spaceKey.value,
    })
    if (merged) {
      toast.add({ severity: 'info', summary: t('capture.duplicateMerged'), life: 4000 })
    } else if (kind.value === 'web' && features.on('Wiki')) {
      toast.add({
        severity: 'success',
        summary: t('capture.webSaved'),
        detail: t('capture.webSavedDetail'),
        life: 7000,
      })
    } else {
      toast.add({ severity: 'success', summary: t('capture.saved'), detail: t('capture.savedDetail'), life: 6000 })
    }
    visible.value = false
    if (kind.value === 'web' && features.on('Wiki')) {
      void router.push({ name: 'knowledge-queue' })
    }
    emit('saved')
    window.dispatchEvent(new CustomEvent('raavi:capture-saved'))
  } finally {
    busy.value = false
  }
}
</script>

<template>
  <Dialog
    v-model:visible="visible"
    modal
    :header="t('capture.title')"
    :style="{ inlineSize: 'min(28rem, 95vw)' }"
    data-testid="quick-capture-dialog"
  >
    <p class="muted intro">{{ t('capture.intro') }}</p>
    <div class="field">
      <span id="cap-kind">{{ t('capture.kind') }}</span>
      <SelectButton v-model="kind" :options="kindOptions" option-label="label" option-value="value" aria-labelledby="cap-kind" />
    </div>
    <label class="field" for="cap-title">{{ t('capture.titleLabel') }}</label>
    <InputText id="cap-title" v-model="title" class="wide" data-testid="capture-title" />
    <template v-if="showSpacePicker">
      <label class="field" for="cap-space">{{ t('capture.spaceLabel') }}</label>
      <Select
        id="cap-space"
        v-model="spaceKey"
        :options="spaceOptions"
        option-label="name"
        option-value="key"
        class="wide"
        data-testid="capture-space"
      />
      <p class="hint muted">{{ t('capture.spaceHint') }}</p>
    </template>
    <label class="field" for="cap-body">{{ bodyLabel }}</label>
    <Textarea id="cap-body" v-model="body" rows="4" class="wide" :dir="kind === 'link' || kind === 'web' ? 'ltr' : 'auto'" data-testid="capture-body" />
    <p v-if="kind === 'web'" class="hint muted">{{ t('capture.webHint') }}</p>
    <p v-if="duplicateUrl" class="hint warn" data-testid="capture-duplicate-hint">{{ t('capture.duplicateHint') }}</p>
    <p class="hint muted shortcut" data-testid="capture-shortcut-hint">{{ t('capture.shortcutHint') }}</p>
    <template #footer>
      <Button :label="t('common.cancel')" text @click="visible = false" />
      <Button :label="t('capture.save')" icon="pi pi-check" :disabled="!valid" :loading="busy" data-testid="capture-save" @click="save" />
    </template>
  </Dialog>
</template>

<style scoped>
.intro {
  margin-block-start: 0;
}
.field {
  display: block;
  margin-block: var(--raavi-space-2) 0;
}
.wide {
  inline-size: 100%;
  margin-block-start: var(--raavi-space-1);
}
.hint {
  font-size: 0.9rem;
  margin-block-end: 0;
}
.warn {
  color: var(--p-orange-500);
}
.muted {
  color: var(--raavi-text-muted);
}
</style>