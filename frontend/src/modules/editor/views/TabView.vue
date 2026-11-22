<script setup lang="ts">
import { NodeViewContent, NodeViewWrapper, nodeViewProps } from '@tiptap/vue-3'
defineProps(nodeViewProps)
</script>

<template>
  <NodeViewWrapper class="raavi-tab-pane" :data-label="node.attrs.label">
    <NodeViewContent />
  </NodeViewWrapper>
</template>

<style>
/* Tabs are shown/hidden by the parent TabsView based on activeTab index. */
.raavi-tab-pane { display: block; }
</style>
