<script setup lang="ts">
import { ref } from 'vue'
import { NodeViewWrapper, NodeViewContent, nodeViewProps } from '@tiptap/vue-3'
import { useI18n } from 'vue-i18n'

/**
 * Excerpt block: marks a named section of a page as an excerpt that other pages can include
 * via the Include macro (useExcerpt: true). Visual wrapper with a badge; inner content is fully editable.
 */
const props = defineProps(nodeViewProps)
const { t } = useI18n()

const editingName = ref(false)
const draftName = ref(String(props.node.attrs.named ?? ''))

function saveName() {
  props.updateAttributes({ named: draftName.value.trim() })
  editingName.value = false
}
</script>

<script lang="ts">
export default { name: 'ExcerptView' }
</script>

<template>
  <NodeViewWrapper class="raavi-excerpt" data-testid="excerpt">
    <header class="excerpt-head" contenteditable="false">
      <span class="badge">{{ t('editor.excerpt.badge') }}</span>
      <template v-if="editor.isEditable">
        <template v-if="editingName">
          <input
            v-model="draftName"
            class="name-input"
            maxlength="100"
            :placeholder="t('editor.excerpt.namePlaceholder')"
            data-testid="excerpt-name"
            @keydown.enter.prevent="saveName"
            @keydown.escape="editingName = false"
          />
          <button type="button" @click="saveName">{{ t('common.save') }}</button>
          <button type="button" @click="editingName = false">{{ t('common.cancel') }}</button>
        </template>
        <template v-else>
          <span v-if="node.attrs.named" class="excerpt-name" dir="auto">{{ node.attrs.named }}</span>
          <button type="button" class="rename-btn" @click="editingName = true; draftName = node.attrs.named ?? ''">
            {{ node.attrs.named ? t('editor.excerpt.rename') : t('editor.excerpt.addName') }}
          </button>
        </template>
      </template>
      <span v-else-if="node.attrs.named" class="excerpt-name" dir="auto">{{ node.attrs.named }}</span>
    </header>
    <NodeViewContent class="excerpt-content" />
  </NodeViewWrapper>
</template>

<style scoped>
.raavi-excerpt {
  border: 2px dashed var(--raavi-border);
  border-radius: var(--raavi-radius-sm);
  padding: var(--raavi-space-3);
  margin-block: var(--raavi-space-3);
  position: relative;
}
.excerpt-head {
  display: flex;
  align-items: center;
  flex-wrap: wrap;
  gap: var(--raavi-space-2);
  margin-block-end: var(--raavi-space-2);
  font-size: 0.8rem;
}
.badge {
  background: #dbeafe;
  color: #1e40af;
  padding: 2px 8px;
  border-radius: 10px;
  font-weight: 600;
  letter-spacing: 0.03em;
}
:global([data-theme='dark']) .badge { background: #1e3a5f; color: #93c5fd; }
.excerpt-name { color: var(--raavi-text-muted); font-style: italic; }
.rename-btn { font-size: 0.75rem; }
.name-input { font: inherit; font-size: 0.85rem; padding: 2px 6px; border: 1px solid var(--raavi-border); border-radius: 4px; background: var(--raavi-bg); color: inherit; }
.excerpt-content { padding-inline-start: var(--raavi-space-1); }
</style>
