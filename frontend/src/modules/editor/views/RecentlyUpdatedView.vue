<script setup lang="ts">
import { onMounted, ref, watch } from 'vue'
import { NodeViewWrapper, nodeViewProps } from '@tiptap/vue-3'
import { useI18n } from 'vue-i18n'
import { useRoute } from 'vue-router'
import { contentRoute, wikiApi } from '@/core/api/wiki'

interface PageSummary { id: string; title: string; slug: string; spaceKey: string; updatedAt: string }

const props = defineProps(nodeViewProps)
const { t, locale } = useI18n()
const route = useRoute()
const pages = ref<PageSummary[]>([])
const state = ref<'idle' | 'loading' | 'ready' | 'error'>('idle')

const currentSpaceKey = () => typeof route.params.key === 'string' ? route.params.key : null

async function load() {
  const key = (props.node.attrs.spaceKey as string) || currentSpaceKey()
  if (!key) { state.value = 'idle'; return }
  state.value = 'loading'
  try {
    const limit = Math.min(50, Math.max(1, Number(props.node.attrs.limit) || 10))
    const data = await wikiApi.recentlyUpdated(key, limit)
    pages.value = data
    state.value = 'ready'
  } catch {
    state.value = 'error'
  }
}

onMounted(load)
watch(() => [props.node.attrs.limit, props.node.attrs.spaceKey, route.params.key], load)

function relTime(iso: string) {
  try {
    const diff = Date.now() - new Date(iso).getTime()
    const mins = Math.floor(diff / 60000)
    if (mins < 60) return t('editor.recentlyUpdated.minsAgo', { n: mins })
    const hours = Math.floor(mins / 60)
    if (hours < 24) return t('editor.recentlyUpdated.hoursAgo', { n: hours })
    const days = Math.floor(hours / 24)
    return t('editor.recentlyUpdated.daysAgo', { n: days })
  } catch { return iso }
}
</script>

<template>
  <NodeViewWrapper class="raavi-recently-updated" contenteditable="false">
    <div class="ru-header">
      <i class="pi pi-history ru-icon" aria-hidden="true" />
      <span class="ru-title">{{ t('editor.recentlyUpdated.title') }}</span>
      <span v-if="editor.isEditable" class="ru-config">
        {{ t('editor.recentlyUpdated.limit') }}:
        <select
          :value="node.attrs.limit || 10"
          class="ru-select"
          @change="e => updateAttributes({ limit: Number((e.target as HTMLSelectElement).value) })"
        >
          <option v-for="n in [5, 10, 20, 30]" :key="n" :value="n">{{ n }}</option>
        </select>
      </span>
    </div>
    <div v-if="state === 'loading'" class="ru-loading">
      <i class="pi pi-spin pi-spinner" aria-hidden="true" /> {{ t('editor.loading') }}
    </div>
    <div v-else-if="state === 'error'" class="ru-error">{{ t('editor.error') }}</div>
    <div v-else-if="state === 'idle'" class="ru-placeholder">{{ t('editor.recentlyUpdated.noSpace') }}</div>
    <ul v-else-if="pages.length" class="ru-list">
      <li v-for="p in pages" :key="p.id" class="ru-item">
        <router-link :to="contentRoute({ id: p.id, slug: p.slug, spaceKey: p.spaceKey })" class="ru-link">
          <i class="pi pi-file ru-page-icon" aria-hidden="true" />
          <span class="ru-page-title">{{ p.title }}</span>
        </router-link>
        <time class="ru-time" :datetime="p.updatedAt">{{ relTime(p.updatedAt) }}</time>
      </li>
    </ul>
    <div v-else class="ru-empty">{{ t('editor.recentlyUpdated.empty') }}</div>
  </NodeViewWrapper>
</template>

<style scoped>
.raavi-recently-updated { border: 1px solid var(--raavi-border); border-radius: var(--raavi-radius); padding: var(--raavi-space-3); margin-block: var(--raavi-space-2); }
.ru-header { display: flex; align-items: center; gap: var(--raavi-space-2); margin-block-end: var(--raavi-space-3); }
.ru-icon { color: var(--raavi-primary); }
.ru-title { font-weight: 600; flex: 1; }
.ru-config { display: flex; align-items: center; gap: var(--raavi-space-1); font-size: 0.8rem; color: var(--raavi-text-secondary); }
.ru-select { font-size: 0.8rem; border: 1px solid var(--raavi-border); border-radius: var(--raavi-radius-sm); padding: 1px 4px; background: var(--raavi-surface); color: inherit; }
.ru-list { list-style: none; padding: 0; margin: 0; display: flex; flex-direction: column; gap: var(--raavi-space-1); }
.ru-item { display: flex; align-items: center; gap: var(--raavi-space-2); }
.ru-link { display: flex; align-items: center; gap: var(--raavi-space-2); flex: 1; color: var(--raavi-primary); text-decoration: none; min-width: 0; }
.ru-link:hover { text-decoration: underline; }
.ru-page-icon { font-size: 0.85rem; color: var(--raavi-text-secondary); flex-shrink: 0; }
.ru-page-title { overflow: hidden; text-overflow: ellipsis; white-space: nowrap; }
.ru-time { font-size: 0.78rem; color: var(--raavi-text-secondary); white-space: nowrap; }
.ru-loading, .ru-error, .ru-empty, .ru-placeholder { color: var(--raavi-text-secondary); font-size: 0.9rem; padding: var(--raavi-space-2) 0; }
</style>
