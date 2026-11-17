<script setup lang="ts">
import { NodeViewContent, NodeViewWrapper, nodeViewProps } from '@tiptap/vue-3'
import { useI18n } from 'vue-i18n'

const props = defineProps(nodeViewProps)
const { t } = useI18n()

const distributions = ['equal', 'left-wide', 'right-wide'] as const
type Distribution = typeof distributions[number]

function setDist(d: Distribution) {
  props.updateAttributes({ distribution: d })
}
</script>

<template>
  <NodeViewWrapper class="raavi-columns-wrapper" :data-distribution="node.attrs.distribution || 'equal'">
    <div v-if="editor.isEditable" class="columns-toolbar" contenteditable="false">
      <span class="columns-toolbar-label">{{ t('editor.columns.layout') }}</span>
      <button
        v-for="d in distributions"
        :key="d"
        type="button"
        class="dist-btn"
        :class="{ active: (node.attrs.distribution || 'equal') === d }"
        :title="t(`editor.columns.dist.${d}`)"
        @click="setDist(d)"
      >
        <i :class="d === 'equal' ? 'pi pi-th-large' : d === 'left-wide' ? 'pi pi-align-left' : 'pi pi-align-right'" aria-hidden="true" />
      </button>
    </div>
    <NodeViewContent :class="`raavi-columns raavi-columns-${node.attrs.distribution || 'equal'}`" />
  </NodeViewWrapper>
</template>

<style scoped>
.raavi-columns-wrapper { margin-block: var(--raavi-space-3); }
.columns-toolbar {
  display: flex; align-items: center; gap: var(--raavi-space-2);
  padding: var(--raavi-space-1) var(--raavi-space-2);
  background: var(--raavi-surface-raised); border-radius: var(--raavi-radius-sm) var(--raavi-radius-sm) 0 0;
  border: 1px solid var(--raavi-border); border-bottom: none; font-size: 0.75rem;
}
.columns-toolbar-label { color: var(--raavi-text-secondary); flex: 1; }
.dist-btn { background: none; border: 1px solid transparent; border-radius: var(--raavi-radius-sm); padding: 2px 4px; cursor: pointer; color: var(--raavi-text-secondary); }
.dist-btn.active, .dist-btn:hover { border-color: var(--raavi-primary); color: var(--raavi-primary); }
:global(.raavi-columns) { display: grid; gap: var(--raavi-space-4); }
:global(.raavi-columns-equal) { grid-template-columns: repeat(auto-fit, minmax(0, 1fr)); }
:global(.raavi-columns-left-wide) { grid-template-columns: 2fr 1fr; }
:global(.raavi-columns-right-wide) { grid-template-columns: 1fr 2fr; }
:global(.raavi-column) { min-width: 0; padding: var(--raavi-space-2); border: 1px dashed transparent; border-radius: var(--raavi-radius-sm); }
:global(.ProseMirror-focused .raavi-column) { border-color: var(--raavi-border); }
</style>
