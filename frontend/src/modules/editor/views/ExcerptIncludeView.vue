<script setup lang="ts">
import { onMounted, ref, watch } from 'vue'
import { NodeViewWrapper, nodeViewProps } from '@tiptap/vue-3'
import { useI18n } from 'vue-i18n'
import { wikiApi, contentRoute } from '@/core/api/wiki'

interface ExcerptData { pageId: string; title: string; html: string }

const props = defineProps(nodeViewProps)
const { t } = useI18n()
const data = ref<ExcerptData | null>(null)
const state = ref<'idle' | 'loading' | 'ready' | 'error'>('idle')
const searchQuery = ref('')
const searchResults = ref<{ id: string; title: string; spaceKey: string }[]>([])

async function load() {
  const pageId = props.node.attrs.pageId
  if (!pageId) { state.value = 'idle'; return }
  state.value = 'loading'
  try {
    const excerpt = await wikiApi.getExcerpt(pageId)
    data.value = excerpt
    state.value = 'ready'
  } catch {
    state.value = 'error'
  }
}

async function search() {
  if (!searchQuery.value.trim()) { searchResults.value = []; return }
  try {
    const res = await wikiApi.searchPages(searchQuery.value, 10)
    searchResults.value = res
  } catch {
    searchResults.value = []
  }
}

function pick(page: { id: string; title: string }) {
  props.updateAttributes({ pageId: page.id, pageTitle: page.title })
  searchQuery.value = ''
  searchResults.value = []
}

onMounted(load)
watch(() => props.node.attrs.pageId, load)
</script>

<template>
  <NodeViewWrapper class="raavi-excerpt-include" :class="{ 'no-panel': node.attrs.noPanelStyle }" contenteditable="false">
    <!-- Edit mode: page picker -->
    <template v-if="editor.isEditable && !node.attrs.pageId">
      <div class="ei-picker">
        <i class="pi pi-file-import ei-icon" aria-hidden="true" />
        <span class="ei-label">{{ t('editor.excerptInclude.pick') }}</span>
        <input
          v-model="searchQuery"
          class="ei-search"
          type="text"
          :placeholder="t('editor.excerptInclude.searchPlaceholder')"
          @input="search"
        />
        <ul v-if="searchResults.length" class="ei-results">
          <li v-for="r in searchResults" :key="r.id" class="ei-result" @click="pick(r)">
            <i class="pi pi-file" aria-hidden="true" /> {{ r.title }}
          </li>
        </ul>
      </div>
    </template>

    <!-- Configured: show excerpt -->
    <template v-else>
      <div class="ei-head">
        <i class="pi pi-file-import ei-icon" aria-hidden="true" />
        <span class="ei-title">{{ node.attrs.pageTitle || t('editor.excerptInclude.unnamed') }}</span>
        <label v-if="editor.isEditable" class="ei-toggle">
          <input type="checkbox" :checked="node.attrs.noPanelStyle" @change="e => updateAttributes({ noPanelStyle: (e.target as HTMLInputElement).checked })" />
          {{ t('editor.excerptInclude.noPanelStyle') }}
        </label>
        <button v-if="editor.isEditable" type="button" class="ei-clear" :title="t('editor.excerptInclude.clear')" @click="updateAttributes({ pageId: null, pageTitle: '' })">
          <i class="pi pi-times" />
        </button>
      </div>
      <div v-if="state === 'loading'" class="ei-state"><i class="pi pi-spin pi-spinner" /> {{ t('editor.loading') }}</div>
      <div v-else-if="state === 'error'" class="ei-state ei-error">{{ t('editor.error') }}</div>
      <div v-else-if="state === 'idle'" class="ei-state">{{ t('editor.excerptInclude.noExcerpt') }}</div>
      <div v-else-if="data" class="ei-body" v-html="data.html" />
    </template>
  </NodeViewWrapper>
</template>

<style scoped>
.raavi-excerpt-include { border: 1px solid var(--raavi-border); border-radius: var(--raavi-radius); padding: var(--raavi-space-3); margin-block: var(--raavi-space-2); background: var(--raavi-surface-raised); }
.raavi-excerpt-include.no-panel { border: none; background: none; padding: 0; }
.ei-head { display: flex; align-items: center; gap: var(--raavi-space-2); margin-block-end: var(--raavi-space-2); }
.ei-icon { color: var(--raavi-primary); }
.ei-title { font-weight: 600; flex: 1; }
.ei-toggle { display: flex; align-items: center; gap: 4px; font-size: 0.8rem; color: var(--raavi-text-secondary); cursor: pointer; }
.ei-clear { background: none; border: none; cursor: pointer; color: var(--raavi-text-secondary); padding: 2px; }
.ei-clear:hover { color: var(--p-red-500, #ef4444); }
.ei-picker { display: flex; align-items: center; gap: var(--raavi-space-2); flex-wrap: wrap; position: relative; }
.ei-label { color: var(--raavi-text-secondary); font-size: 0.9rem; }
.ei-search { flex: 1; min-width: 200px; border: 1px solid var(--raavi-border); border-radius: var(--raavi-radius-sm); padding: var(--raavi-space-1) var(--raavi-space-2); font: inherit; background: var(--raavi-surface); color: inherit; }
.ei-results { position: absolute; top: 100%; inset-inline-start: 0; inset-inline-end: 0; background: var(--raavi-surface); border: 1px solid var(--raavi-border); border-radius: var(--raavi-radius-sm); list-style: none; padding: 0; margin: 2px 0 0; z-index: 10; max-height: 200px; overflow-y: auto; }
.ei-result { padding: var(--raavi-space-1) var(--raavi-space-2); cursor: pointer; display: flex; align-items: center; gap: var(--raavi-space-2); font-size: 0.9rem; }
.ei-result:hover { background: var(--raavi-surface-raised); }
.ei-state { color: var(--raavi-text-secondary); font-size: 0.9rem; }
.ei-error { color: var(--p-red-500, #ef4444); }
.ei-body :deep(> *:first-child) { margin-block-start: 0; }
.ei-body :deep(> *:last-child) { margin-block-end: 0; }
</style>
