<script setup lang="ts">
import { ref, watch } from 'vue'
import { NodeViewContent, NodeViewWrapper, nodeViewProps } from '@tiptap/vue-3'
import { useI18n } from 'vue-i18n'

const props = defineProps(nodeViewProps)
const { t } = useI18n()

function tabLabels(): string[] {
  const labels: string[] = []
  props.node.forEach((child: { attrs: Record<string, unknown> }) => {
    labels.push((child.attrs.label as string | undefined) || t('editor.tabs.defaultTab'))
  })
  return labels
}

const active = ref(Number(props.node.attrs.activeTab) || 0)

watch(active, (v) => props.updateAttributes({ activeTab: v }))

function addTab() {
  if (props.node.childCount >= 8) return
  const pos = props.getPos()
  if (pos === undefined) return
  props.editor
    .chain()
    .focus()
    .insertContentAt(pos + props.node.nodeSize - 1, { type: 'tab', attrs: { label: `${t('editor.tabs.defaultTab')} ${props.node.childCount + 1}` }, content: [{ type: 'paragraph' }] })
    .run()
  active.value = props.node.childCount
}

function renameTab(i: number) {
  const labels = tabLabels()
  const name = window.prompt(t('editor.tabs.rename'), labels[i] ?? '')
  if (name === null) return
  const pos = props.getPos()
  if (pos === undefined) return
  const start = pos + 1
  let offset = 0
  props.node.forEach((child: { nodeSize: number }, _p: number, idx: number) => {
    if (idx === i) {
      const nodePos = start + offset
      props.editor.chain().focus().command(({ tr }) => {
        tr.setNodeAttribute(nodePos, 'label', name.trim() || t('editor.tabs.defaultTab'))
        return true
      }).run()
    }
    offset += child.nodeSize
  })
}

function removeTab(i: number) {
  if (props.node.childCount <= 1) return
  const pos = props.getPos()
  if (pos === undefined) return
  const start = pos + 1
  let offset = 0
  props.node.forEach((child: { nodeSize: number }, _p: number, idx: number) => {
    if (idx === i) {
      const from = start + offset
      const to = from + child.nodeSize
      props.editor.chain().focus().deleteRange({ from, to }).run()
      active.value = Math.max(0, i - 1)
    }
    offset += child.nodeSize
  })
}
</script>

<template>
  <NodeViewWrapper class="raavi-tabs-wrapper">
    <div class="tabs-header" contenteditable="false">
      <button
        v-for="(label, i) in tabLabels()"
        :key="i"
        type="button"
        class="tab-btn"
        :class="{ active: active === i }"
        @click="active = i"
        @dblclick="editor.isEditable && renameTab(i)"
      >
        {{ label }}
        <button v-if="editor.isEditable && tabLabels().length > 1" type="button" class="remove-tab" :aria-label="t('common.remove')" @click.stop="removeTab(i)">×</button>
      </button>
      <button v-if="editor.isEditable && node.childCount < 8" type="button" class="add-tab" :aria-label="t('editor.tabs.add')" @click="addTab">+</button>
    </div>
    <NodeViewContent class="tabs-body" :data-active-tab="active" />
  </NodeViewWrapper>
</template>

<style scoped>
.raavi-tabs-wrapper { margin-block: var(--raavi-space-3); border: 1px solid var(--raavi-border); border-radius: var(--raavi-radius-md); overflow: hidden; }
.tabs-header { display: flex; gap: 0; border-block-end: 1px solid var(--raavi-border); background: var(--raavi-surface-raised); flex-wrap: wrap; }
.tab-btn { background: none; border: none; border-block-end: 2px solid transparent; padding: var(--raavi-space-2) var(--raavi-space-3); cursor: pointer; font-size: 0.9rem; color: var(--raavi-text-muted); display: flex; align-items: center; gap: var(--raavi-space-1); }
.tab-btn.active { color: var(--p-primary-color); border-block-end-color: var(--p-primary-color); background: var(--raavi-surface); }
.tab-btn:hover:not(.active) { background: var(--raavi-hover); }
.remove-tab { background: none; border: none; cursor: pointer; color: var(--raavi-text-muted); font-size: 1rem; line-height: 1; padding: 0 2px; }
.add-tab { background: none; border: none; border-inline-start: 1px solid var(--raavi-border); padding: var(--raavi-space-2) var(--raavi-space-3); cursor: pointer; color: var(--raavi-text-muted); font-size: 1rem; }
.add-tab:hover { color: var(--p-primary-color); }
/* Show only the active tab's content. Each tab is a direct child of the NodeViewContent root. */
.tabs-body { padding: var(--raavi-space-3); min-block-size: 3rem; }
:global(.raavi-tabs-wrapper .tabs-body > .tiptap-node-view:not([data-node-index])) { display: block; }
</style>
