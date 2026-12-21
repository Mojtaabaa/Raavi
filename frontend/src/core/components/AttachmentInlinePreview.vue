<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import { attachmentPreviewKind, attachmentTextPreviewMaxBytes } from '@/core/media/attachmentPreview'

const props = defineProps<{
  previewUrl: string
  officePreviewUrl?: string | null
  fileName: string
  mediaType: string
}>()

const { t } = useI18n()

const kind = computed(() => attachmentPreviewKind(props.mediaType, props.fileName))
const text = ref<string | null>(null)
const textTruncated = ref(false)
const textError = ref(false)

watch(
  () => [props.previewUrl, kind.value] as const,
  async () => {
    text.value = null
    textTruncated.value = false
    textError.value = false
    if (kind.value !== 'text') return
    try {
      const r = await fetch(props.previewUrl, { credentials: 'same-origin' })
      if (!r.ok) {
        textError.value = true
        return
      }
      const buf = await r.arrayBuffer()
      textTruncated.value = buf.byteLength > attachmentTextPreviewMaxBytes
      const slice = textTruncated.value ? buf.slice(0, attachmentTextPreviewMaxBytes) : buf
      text.value = new TextDecoder('utf-8', { fatal: false }).decode(slice)
    } catch {
      textError.value = true
    }
  },
  { immediate: true },
)

</script>

<template>
  <img
    v-if="kind === 'image'"
    class="attach-preview-img"
    :src="previewUrl"
    :alt="fileName"
    loading="lazy"
    data-testid="attach-preview-img"
  />
  <iframe
    v-else-if="kind === 'office'"
    class="attach-preview-frame attach-preview-office"
    :src="officePreviewUrl ?? previewUrl"
    :title="fileName"
    data-testid="attach-preview-office"
  />
  <iframe
    v-else-if="kind === 'svg' || kind === 'pdf'"
    class="attach-preview-frame"
    :src="previewUrl"
    :title="fileName"
    :data-testid="kind === 'pdf' ? 'attach-preview-pdf' : 'attach-preview-svg'"
  />
  <audio
    v-else-if="kind === 'audio'"
    class="attach-preview-audio"
    controls
    preload="metadata"
    :src="previewUrl"
    :aria-label="fileName"
    data-testid="attach-preview-audio"
  />
  <video
    v-else-if="kind === 'video'"
    class="attach-preview-video"
    controls
    preload="metadata"
    :src="previewUrl"
    :aria-label="fileName"
    data-testid="attach-preview-video"
  />
  <div v-else-if="kind === 'text'" class="attach-preview-text-wrap">
    <p v-if="textError" class="muted small">{{ t('tasks.attachmentsPreviewTextFailed') }}</p>
    <pre v-else-if="text != null" class="attach-preview-text" dir="auto">{{ text }}</pre>
    <p v-else class="muted small">{{ t('common.loading') }}</p>
    <p v-if="textTruncated" class="muted small">{{ t('tasks.attachmentsPreviewTruncated') }}</p>
  </div>
</template>

<style scoped>
.attach-preview-img {
  max-inline-size: 100%;
  max-block-size: 16rem;
  border: 1px solid var(--raavi-border);
  border-radius: var(--raavi-radius-sm);
  object-fit: contain;
}
.attach-preview-frame {
  inline-size: 100%;
  min-block-size: 12rem;
  max-block-size: 20rem;
  border: 1px solid var(--raavi-border);
  border-radius: var(--raavi-radius-sm);
}
.attach-preview-audio {
  inline-size: 100%;
  max-inline-size: 28rem;
}
.attach-preview-video {
  inline-size: 100%;
  max-block-size: 20rem;
  border: 1px solid var(--raavi-border);
  border-radius: var(--raavi-radius-sm);
  background: var(--raavi-surface-2);
}
.attach-preview-text-wrap {
  inline-size: 100%;
}
.attach-preview-text {
  margin: 0;
  padding: var(--raavi-space-2);
  max-block-size: 16rem;
  overflow: auto;
  border: 1px solid var(--raavi-border);
  border-radius: var(--raavi-radius-sm);
  font-size: 0.85rem;
  white-space: pre-wrap;
  word-break: break-word;
  background: var(--raavi-surface-2);
}
.small {
  font-size: 0.85rem;
}
</style>