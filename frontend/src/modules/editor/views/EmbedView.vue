<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import { NodeViewWrapper, nodeViewProps } from '@tiptap/vue-3'
import { useI18n } from 'vue-i18n'
import Select from 'primevue/select'
import InputText from 'primevue/inputtext'
import Button from 'primevue/button'
import { buildEmbedSrc } from '../embedUrl'

const props = defineProps(nodeViewProps)
const { t } = useI18n()

const provider = computed(() => String(props.node.attrs.provider ?? 'youtube'))
const reference = computed(() => String(props.node.attrs.reference ?? ''))
const title = computed(() => String(props.node.attrs.title ?? ''))

const editing = ref(!reference.value.trim())
const draftProvider = ref(provider.value)
const draftRef = ref(reference.value)
const draftTitle = ref(title.value)

watch([provider, reference], () => {
  if (!editing.value) return
  draftProvider.value = provider.value
  draftRef.value = reference.value
  draftTitle.value = title.value
})

const providers = computed(() =>
  (['youtube', 'vimeo', 'openstreetmap', 'googlemaps'] as const).map((value) => ({
    value,
    label: t(`editor.embed.providers.${value}`),
  })),
)

const src = computed(() => buildEmbedSrc(provider.value, reference.value))
const invalid = computed(() => reference.value.trim().length > 0 && !src.value)

function apply() {
  const ref = draftRef.value.trim()
  if (!ref || !buildEmbedSrc(draftProvider.value, ref)) return
  props.updateAttributes({
    provider: draftProvider.value,
    reference: ref,
    title: draftTitle.value.trim(),
  })
  editing.value = false
}

function iframeTitle() {
  const custom = title.value.trim()
  return custom || t(`editor.embed.providers.${provider.value}`)
}
</script>

<template>
  <NodeViewWrapper as="div" class="media-embed" data-testid="media-embed">
    <div v-if="editing && editor.isEditable" class="editor" data-testid="media-embed-editor">
      <Select v-model="draftProvider" :options="providers" option-label="label" option-value="value" :aria-label="t('editor.embed.provider')" data-testid="embed-provider" />
      <InputText v-model="draftRef" dir="ltr" class="ref" :placeholder="t(`editor.embed.hint.${draftProvider}`)" maxlength="500" data-testid="embed-reference" @keydown.enter.prevent="apply" />
      <InputText v-model="draftTitle" :placeholder="t('editor.embed.titleOptional')" maxlength="200" data-testid="embed-title" />
      <Button type="button" :label="t('common.save')" :disabled="!buildEmbedSrc(draftProvider, draftRef.trim())" data-testid="embed-apply" @click="apply" />
    </div>
    <div v-else-if="src" class="frame-wrap" :class="{ invalid }">
      <iframe :src="src" :title="iframeTitle()" loading="lazy" referrerpolicy="no-referrer" sandbox="allow-scripts allow-same-origin allow-presentation" allowfullscreen data-testid="embed-iframe" @dblclick="editing = editor.isEditable" />
    </div>
    <button v-else type="button" class="placeholder" data-testid="embed-placeholder" @click="editing = editor.isEditable">
      {{ t('editor.embed.placeholder') }}
    </button>
    <p v-if="invalid && !editing" class="warn">{{ t('editor.embed.invalid') }}</p>
  </NodeViewWrapper>
</template>

<style scoped>
.media-embed { margin-block: 0.75rem; }
.editor { display: grid; gap: 0.5rem; }
.ref { font-family: ui-monospace, monospace; }
.frame-wrap { position: relative; inline-size: 100%; aspect-ratio: 16 / 9; border-radius: var(--raavi-radius-sm); overflow: hidden; border: 1px solid var(--raavi-border); background: var(--raavi-surface); }
.frame-wrap iframe { position: absolute; inset: 0; inline-size: 100%; block-size: 100%; border: 0; }
.frame-wrap.invalid { border-color: var(--p-red-500, #dc2626); }
.placeholder { inline-size: 100%; padding: 1rem; border: 1px dashed var(--raavi-border); border-radius: var(--raavi-radius-sm); background: var(--raavi-surface); cursor: pointer; text-align: start; color: var(--raavi-text-muted); }
.warn { margin: 0.35rem 0 0; color: var(--p-red-500, #dc2626); font-size: 0.85rem; }
</style>