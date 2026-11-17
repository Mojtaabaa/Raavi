<script setup lang="ts">
import { ref, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import { useRouter } from 'vue-router'
import { aiApi, type SearchHit } from '@/core/api/ai'

const props = defineProps<{ pageId: string }>()
const { t } = useI18n()
const router = useRouter()

const hits = ref<SearchHit[]>([])
const loaded = ref(false)

watch(() => props.pageId, async (id) => {
  loaded.value = false
  hits.value = []
  try {
    const res = await aiApi.relatedPages(id, 5)
    hits.value = res.hits
  } catch {
    // silently ignore — the section simply stays hidden
  } finally {
    loaded.value = true
  }
}, { immediate: true })

function open(hit: SearchHit) {
  router.push({ name: 'page', params: { spaceKey: hit.spaceKey, pageId: hit.contentId } })
}
</script>

<template>
  <section v-if="loaded && hits.length" class="related-panel" data-testid="related-pages-panel">
    <h3 class="heading">{{ t('wiki.ai.relatedPages') }}</h3>
    <ul class="list">
      <li v-for="hit in hits" :key="hit.contentId" class="item">
        <button class="link" @click="open(hit)">{{ hit.title }}</button>
        <p v-if="hit.snippet" class="snippet" dir="auto">{{ hit.snippet }}</p>
      </li>
    </ul>
  </section>
</template>

<style scoped>
.related-panel { margin-block-start: var(--raavi-space-4); }
.heading { font-size: 0.9rem; font-weight: 600; color: var(--raavi-text-muted); margin-block-end: var(--raavi-space-2); }
.list { list-style: none; margin: 0; padding: 0; display: grid; gap: var(--raavi-space-2); }
.item { border: 1px solid var(--raavi-border); border-radius: var(--raavi-radius-sm); padding: var(--raavi-space-2); }
.link { background: none; border: none; padding: 0; cursor: pointer; color: var(--raavi-primary); font-weight: 600; text-align: start; }
.link:hover { text-decoration: underline; }
.snippet { margin: var(--raavi-space-1) 0 0; font-size: 0.85rem; color: var(--raavi-text-muted); white-space: pre-wrap; }
</style>
