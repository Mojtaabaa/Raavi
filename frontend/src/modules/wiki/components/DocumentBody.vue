<script setup lang="ts">
import { ref } from 'vue'
import type { RaaviDoc } from '@/core/api/wiki'
import RaaviEditor from '@/modules/editor/components/RaaviEditor.vue'
import type { AnchorHighlight, TextQuote } from '@/modules/editor/extensions/commentAnchors'

/** Read view of a page body: the editor schema in read-only mode. showLineNumbers adds a CSS counter to each top-level block. */
withDefaults(defineProps<{ doc: RaaviDoc | null; anchors?: AnchorHighlight[] | null; activeAnchor?: string | null; showLineNumbers?: boolean }>(), { anchors: null, activeAnchor: null, showLineNumbers: false })
defineEmits<{ quote: [quote: TextQuote | null]; activate: [id: string]; located: [ids: string[]] }>()

const editorRef = ref<InstanceType<typeof RaaviEditor> | null>(null)

defineExpose({
  getPlainText: () => editorRef.value?.getDocumentPlainText() ?? '',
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
      @quote="(q) => $emit('quote', q)"
      @activate="(id) => $emit('activate', id)"
      @located="(ids) => $emit('located', ids)"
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
