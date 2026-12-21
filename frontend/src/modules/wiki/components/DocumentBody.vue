<script setup lang="ts">
import { ref } from 'vue'
import type { RaaviDoc } from '@/core/api/wiki'
import RaaviEditor from '@/modules/editor/components/RaaviEditor.vue'
import type { AnchorHighlight, TextQuote } from '@/modules/editor/extensions/commentAnchors'
import type { PersonalHighlight } from '@/modules/editor/extensions/personalHighlights'

/** Read view of a page body: the editor schema in read-only mode. showLineNumbers adds a CSS counter to each top-level block. */
withDefaults(
  defineProps<{
    doc: RaaviDoc | null
    anchors?: AnchorHighlight[] | null
    activeAnchor?: string | null
    personalHighlights?: PersonalHighlight[] | null
    activePersonalHighlight?: string | null
    showLineNumbers?: boolean
  }>(),
  { anchors: null, activeAnchor: null, personalHighlights: null, activePersonalHighlight: null, showLineNumbers: false },
)
const emit = defineEmits<{
  quote: [quote: TextQuote | null]
  activate: [id: string]
  located: [ids: string[]]
  highlightClick: [id: string]
  highlightLocated: [ids: string[]]
}>()

const editorRef = ref<InstanceType<typeof RaaviEditor> | null>(null)

defineExpose({
  getPlainText: () => editorRef.value?.getDocumentPlainText() ?? '',
  scrollToPersonalHighlight: (id: string) => editorRef.value?.scrollToPersonalHighlight(id),
})
</script>

<template>
  <div :class="['doc-body-wrap', { 'show-line-numbers': showLineNumbers }]">
    <RaaviEditor
      ref="editorRef"
      :model-value="doc"
      :editable="false"
      :anchors="anchors"
      :active-anchor="activeAnchor"
      :personal-highlights="personalHighlights"
      :active-personal-highlight="activePersonalHighlight"
      @quote="(q) => emit('quote', q)"
      @activate="(id) => emit('activate', id)"
      @located="(ids) => emit('located', ids)"
      @highlight-click="(id) => emit('highlightClick', id)"
      @highlight-located="(ids) => emit('highlightLocated', ids)"
    />
  </div>
</template>

<style>
/* Line numbers: count every direct-child block of .tiptap when the wrapper has .show-line-numbers */
.show-line-numbers .tiptap {
  counter-reset: ln-counter;
  position: relative;
}
.show-line-numbers .tiptap > * {
  counter-increment: ln-counter;
  position: relative;
  padding-inline-start: 3.2rem;
}
.show-line-numbers .tiptap > *::before {
  content: counter(ln-counter);
  position: absolute;
  inset-inline-start: 0;
  inline-size: 2.6rem;
  text-align: end;
  font-size: 0.72rem;
  line-height: inherit;
  padding-block-start: 0.18em;
  color: var(--raavi-text-muted);
  user-select: none;
  pointer-events: none;
  opacity: 0.6;
}
</style>
