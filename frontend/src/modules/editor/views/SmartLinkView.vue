<script setup lang="ts">
import { computed, ref } from 'vue'
import { NodeViewWrapper, nodeViewProps } from '@tiptap/vue-3'
import { useI18n } from 'vue-i18n'

/**
 * Smart Link card: a rich URL preview stored as a document node. The card can be in "card" (block) or
 * "inline" layout. Metadata (title, description, image) is entered manually by the author; a "Fetch"
 * button sends the URL to the backend unfurl endpoint to auto-populate the fields.
 */
const props = defineProps(nodeViewProps)
const { t } = useI18n()

const url = computed(() => String(props.node.attrs.url ?? ''))
const cardTitle = computed(() => String(props.node.attrs.title ?? ''))
const description = computed(() => String(props.node.attrs.description ?? ''))
const image = computed(() => String(props.node.attrs.image ?? ''))
const provider = computed(() => String(props.node.attrs.provider ?? ''))
const layout = computed(() => (props.node.attrs.layout as 'card' | 'inline') || 'card')

const editing = ref(props.editor.isEditable && !url.value)
const fetching = ref(false)
const fetchError = ref(false)

const draftUrl = ref(url.value)
const draftTitle = ref(cardTitle.value)
const draftDescription = ref(description.value)
const draftImage = ref(image.value)
const draftProvider = ref(provider.value)
const draftLayout = ref(layout.value)

function openEditor() {
  if (!props.editor.isEditable) return
  draftUrl.value = url.value
  draftTitle.value = cardTitle.value
  draftDescription.value = description.value
  draftImage.value = image.value
  draftProvider.value = provider.value
  draftLayout.value = layout.value
  editing.value = true
}

async function fetchMeta() {
  if (!draftUrl.value.trim()) return
  fetching.value = true
  fetchError.value = false
  try {
    // Best-effort: use the backend unfurl endpoint if available; silently ignore failures.
    const res = await fetch(`/api/content/unfurl?url=${encodeURIComponent(draftUrl.value.trim())}`)
    if (res.ok) {
      const data = await res.json() as { title?: string; description?: string; image?: string; provider?: string }
      if (data.title && !draftTitle.value) draftTitle.value = data.title
      if (data.description && !draftDescription.value) draftDescription.value = data.description
      if (data.image && !draftImage.value) draftImage.value = data.image
      if (data.provider && !draftProvider.value) draftProvider.value = data.provider
    }
  } catch {
    fetchError.value = true
  } finally {
    fetching.value = false
  }
}

function apply() {
  props.updateAttributes({
    url: draftUrl.value.trim(),
    title: draftTitle.value.trim(),
    description: draftDescription.value.trim(),
    image: draftImage.value.trim(),
    provider: draftProvider.value.trim(),
    layout: draftLayout.value,
  })
  editing.value = false
}

function safeImageSrc(src: string): string {
  try {
    const u = new URL(src)
    return ['https:', 'http:'].includes(u.protocol) ? src : ''
  } catch {
    return ''
  }
}

const displayImage = computed(() => safeImageSrc(image.value))
const displayHost = computed(() => { try { return new URL(url.value).hostname } catch { return url.value } })
</script>

<script lang="ts">
export default { name: 'SmartLinkView' }
</script>

<template>
  <NodeViewWrapper :class="['raavi-smartlink', `layout-${layout}`]" contenteditable="false" data-testid="smart-link">
    <template v-if="!editing">
      <a v-if="url" :href="url" class="card-link" target="_blank" rel="noopener noreferrer" data-testid="smart-link-anchor">
        <img v-if="displayImage" :src="displayImage" class="card-image" alt="" loading="lazy" />
        <div class="card-body">
          <span class="card-provider" dir="ltr">{{ provider || displayHost }}</span>
          <strong class="card-title" dir="auto">{{ cardTitle || url }}</strong>
          <p v-if="description" class="card-desc" dir="auto">{{ description }}</p>
        </div>
      </a>
      <span v-else class="card-empty">{{ t('editor.smartLink.empty') }}</span>
      <button v-if="editor.isEditable" type="button" class="edit-btn" data-testid="smart-link-edit" @click="openEditor">
        {{ t('editor.smartLink.edit') }}
      </button>
    </template>

    <div v-else class="smart-editor">
      <label>
        URL
        <div class="url-row">
          <input
            v-model="draftUrl"
            type="url"
            dir="ltr"
            maxlength="2000"
            :placeholder="t('editor.smartLink.urlPlaceholder')"
            data-testid="smart-link-url"
            @keydown.enter.prevent="fetchMeta"
          />
          <button type="button" :disabled="!draftUrl.trim() || fetching" @click="fetchMeta">
            {{ fetching ? t('common.loading') : t('editor.smartLink.fetch') }}
          </button>
        </div>
        <span v-if="fetchError" class="fetch-error">{{ t('editor.smartLink.fetchError') }}</span>
      </label>
      <label>
        {{ t('editor.smartLink.titleLabel') }}
        <input v-model="draftTitle" maxlength="500" />
      </label>
      <label>
        {{ t('editor.smartLink.descriptionLabel') }}
        <input v-model="draftDescription" maxlength="1000" />
      </label>
      <label>
        {{ t('editor.smartLink.imageLabel') }}
        <input v-model="draftImage" dir="ltr" maxlength="2000" :placeholder="t('editor.smartLink.imageHint')" />
      </label>
      <label>
        {{ t('editor.smartLink.layout') }}
        <select v-model="draftLayout">
          <option value="card">{{ t('editor.smartLink.layoutCard') }}</option>
          <option value="inline">{{ t('editor.smartLink.layoutInline') }}</option>
        </select>
      </label>
      <div class="editor-actions">
        <button type="button" :disabled="!draftUrl.trim()" data-testid="smart-link-apply" @click="apply">{{ t('common.save') }}</button>
        <button type="button" @click="editing = false">{{ t('common.cancel') }}</button>
      </div>
    </div>
  </NodeViewWrapper>
</template>

<style scoped>
.raavi-smartlink {
  margin-block: var(--raavi-space-3);
  position: relative;
}
.card-link {
  display: flex;
  gap: var(--raavi-space-3);
  border: 1px solid var(--raavi-border);
  border-radius: var(--raavi-radius-sm);
  overflow: hidden;
  color: inherit;
  text-decoration: none;
  background: var(--raavi-surface);
  transition: border-color 0.15s;
}
.card-link:hover { border-color: var(--raavi-primary, #3b82f6); }
.card-image { inline-size: 120px; block-size: 90px; object-fit: cover; flex-shrink: 0; }
.card-body { padding: var(--raavi-space-3); flex: 1; overflow: hidden; }
.card-provider { display: block; font-size: 0.75rem; color: var(--raavi-text-muted); margin-block-end: 2px; }
.card-title { display: block; font-size: 0.95rem; overflow: hidden; text-overflow: ellipsis; white-space: nowrap; }
.card-desc { font-size: 0.85rem; color: var(--raavi-text-muted); margin: 4px 0 0; overflow: hidden; display: -webkit-box; -webkit-line-clamp: 2; -webkit-box-orient: vertical; }
.layout-inline .card-link { flex-direction: row; }
.card-empty { color: var(--raavi-text-muted); font-style: italic; cursor: pointer; }
.edit-btn { font-size: 0.75rem; margin-block-start: 4px; }
.smart-editor { border: 1px solid var(--raavi-border); border-radius: var(--raavi-radius-sm); padding: var(--raavi-space-3); background: var(--raavi-surface); display: flex; flex-direction: column; gap: var(--raavi-space-2); }
.smart-editor label { display: flex; flex-direction: column; gap: 4px; font-size: 0.85rem; }
.smart-editor input, .smart-editor select { font: inherit; padding: 4px 8px; border: 1px solid var(--raavi-border); border-radius: 4px; background: var(--raavi-bg); color: inherit; }
.url-row { display: flex; gap: 4px; }
.url-row input { flex: 1; }
.fetch-error { color: #b91c1c; font-size: 0.8rem; }
.editor-actions { display: flex; gap: var(--raavi-space-2); }
</style>
