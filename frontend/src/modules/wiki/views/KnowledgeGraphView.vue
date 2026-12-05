<script setup lang="ts">
import { computed, onMounted, ref, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import { useRoute, useRouter } from 'vue-router'
import { useToast } from 'primevue/usetoast'
import Button from 'primevue/button'
import Select from 'primevue/select'
import Tag from 'primevue/tag'
import { wikiApi, type KnowledgeGraphEdge, type KnowledgeGraph, type KnowledgeGraphNode, type Page } from '@/core/api/wiki'
import { errorMessage } from '@/core/api/errors'
import { useCrumbsStore } from '@/stores/crumbs'
import { spaceTrail } from '@/core/navigation/trail'
import { layoutKnowledgeGraph } from '../graph/layoutKnowledgeGraph'

const { t, te } = useI18n()
const route = useRoute()
const router = useRouter()
const toast = useToast()
const crumbs = useCrumbsStore()

const page = ref<Page | null>(null)
const graph = ref<KnowledgeGraph | null>(null)
const loading = ref(true)
const depth = ref(2)

const depthOptions = [1, 2, 3].map((value) => ({ value, label: String(value) }))

const rootKey = computed(() => graph.value?.nodes.find((n) => n.isRoot)?.nodeKey ?? '')

const layout = computed(() => {
  if (!graph.value) return null
  const w = 900
  const h = 520
  return layoutKnowledgeGraph(
    graph.value.nodes.map((n) => n.nodeKey),
    graph.value.edges.map((e) => ({ sourceNodeKey: e.sourceNodeKey, targetNodeKey: e.targetNodeKey })),
    rootKey.value,
    w,
    h,
  )
})

function labelType(v: string) {
  const key = `wiki.relationships.types.${v}`
  return te(key) ? t(key) : v
}

function nodePageRoute(n: KnowledgeGraphNode) {
  if (n.kind !== 'Content' || !n.contentId || !n.spaceKey) return null
  return { name: 'page' as const, params: { key: n.spaceKey, id: n.contentId, slug: n.slug || undefined } }
}

async function load() {
  const id = route.params.id as string
  loading.value = true
  try {
    const r = await wikiApi.content(id)
    page.value = r.value
    graph.value = await wikiApi.knowledgeGraph(id, depth.value)
    if (page.value) {
      crumbs.set(
        spaceTrail(
          { key: page.value.spaceKey, name: page.value.spaceName },
          t,
          { label: page.value.title, to: { name: 'page', params: { key: page.value.spaceKey, id: page.value.id } } },
          { label: t('wiki.graph.title') },
        ),
      )
    }
  } catch (e) {
    toast.add({ severity: 'error', summary: errorMessage(e, t, te), life: 6000 })
    graph.value = null
  } finally {
    loading.value = false
  }
}

watch(depth, load)
watch(() => route.params.id, load)
onMounted(load)

function edgeMid(e: KnowledgeGraphEdge) {
  const pos = layout.value
  if (!pos) return { x: 0, y: 0 }
  const s = pos.get(e.sourceNodeKey)
  const t = pos.get(e.targetNodeKey)
  if (!s || !t) return { x: 0, y: 0 }
  return { x: (s.x + t.x) / 2, y: (s.y + t.y) / 2 }
}
</script>

<template>
  <div class="kg" data-testid="knowledge-graph-view">
    <header class="head">
      <div>
        <h1>{{ t('wiki.graph.title') }}</h1>
        <p v-if="page" class="muted">
          <RouterLink :to="{ name: 'page', params: { key: page.spaceKey, id: page.id, slug: page.slug || undefined } }">{{ page.title }}</RouterLink>
        </p>
      </div>
      <div class="actions">
        <label for="kg-depth">{{ t('wiki.graph.depth') }}</label>
        <Select input-id="kg-depth" v-model="depth" :options="depthOptions" option-label="label" option-value="value" data-testid="kg-depth" />
        <Button
          :label="t('wiki.graph.backToPage')"
          icon="pi pi-arrow-left"
          text
          @click="page && router.push({ name: 'page', params: { key: page.spaceKey, id: page.id, slug: page.slug || undefined } })"
        />
      </div>
    </header>

    <p v-if="graph?.truncated" class="warn">{{ t('wiki.graph.truncated') }}</p>

    <div v-if="loading" class="muted">{{ t('common.loading') }}</div>
    <template v-else-if="graph && layout">
      <div class="canvas-wrap" role="img" :aria-label="t('wiki.graph.ariaCanvas')">
        <svg class="canvas" viewBox="0 0 900 520" width="100%" height="auto">
          <defs>
            <marker id="kg-arrow" markerWidth="8" markerHeight="8" refX="6" refY="4" orient="auto">
              <path d="M0,0 L8,4 L0,8 Z" fill="var(--p-text-muted-color)" />
            </marker>
          </defs>
          <g v-for="e in graph.edges" :key="e.id">
            <line
              v-if="layout.get(e.sourceNodeKey) && layout.get(e.targetNodeKey)"
              :x1="layout.get(e.sourceNodeKey)!.x"
              :y1="layout.get(e.sourceNodeKey)!.y"
              :x2="layout.get(e.targetNodeKey)!.x"
              :y2="layout.get(e.targetNodeKey)!.y"
              class="edge"
              marker-end="url(#kg-arrow)"
            />
            <text :x="edgeMid(e).x" :y="edgeMid(e).y - 6" class="edge-label" text-anchor="middle">{{ labelType(e.relationshipType) }}</text>
          </g>
          <g v-for="n in graph.nodes" :key="n.nodeKey">
            <circle
              v-if="layout.get(n.nodeKey)"
              :cx="layout.get(n.nodeKey)!.x"
              :cy="layout.get(n.nodeKey)!.y"
              :r="n.isRoot ? 14 : 10"
              :class="['node', n.isRoot ? 'root' : '', n.kind === 'Content' ? 'content' : 'external']"
            />
            <text
              v-if="layout.get(n.nodeKey)"
              :x="layout.get(n.nodeKey)!.x"
              :y="layout.get(n.nodeKey)!.y + 24"
              class="node-label"
              text-anchor="middle"
            >{{ n.title }}</text>
          </g>
        </svg>
      </div>

      <section class="list-alt" :aria-label="t('wiki.graph.listAlt')">
        <h2 class="sr-only">{{ t('wiki.graph.listAlt') }}</h2>
        <ul>
          <li v-for="n in graph.nodes" :key="'li-' + n.nodeKey">
            <Tag v-if="n.isRoot" severity="info" :value="t('wiki.graph.current')" />
            <RouterLink v-if="nodePageRoute(n)" :to="nodePageRoute(n)!" dir="auto">{{ n.title }}</RouterLink>
            <span v-else dir="auto">{{ n.title }}</span>
            <span v-if="n.kind !== 'Content'" class="muted"> · {{ t('wiki.graph.external') }}</span>
          </li>
        </ul>
      </section>
    </template>
    <p v-else class="muted">{{ t('wiki.graph.empty') }}</p>
  </div>
</template>

<style scoped>
.kg { padding: var(--raavi-space-4); max-inline-size: 64rem; margin-inline: auto; }
.head { display: flex; flex-wrap: wrap; justify-content: space-between; gap: var(--raavi-space-3); margin-block-end: var(--raavi-space-3); }
.actions { display: flex; align-items: center; gap: var(--raavi-space-2); flex-wrap: wrap; }
.canvas-wrap { border: 1px solid var(--p-content-border-color); border-radius: var(--p-border-radius-md); background: var(--p-content-background); padding: var(--raavi-space-2); margin-block-end: var(--raavi-space-4); }
.edge { stroke: var(--p-content-border-color); stroke-width: 1.5; }
.edge-label { font-size: 0.65rem; fill: var(--p-text-muted-color); pointer-events: none; }
.node.content { fill: var(--p-primary-color); }
.node.external { fill: var(--p-orange-500); }
.node.root { stroke: var(--p-text-color); stroke-width: 2; }
.node-label { font-size: 0.75rem; fill: var(--p-text-color); pointer-events: none; }
.list-alt ul { list-style: none; padding: 0; margin: 0; display: grid; gap: var(--raavi-space-2); }
.warn { color: var(--p-orange-600); margin-block-end: var(--raavi-space-2); }
.sr-only { position: absolute; inline-size: 1px; block-size: 1px; padding: 0; margin: -1px; overflow: hidden; clip: rect(0, 0, 0, 0); border: 0; }
</style>