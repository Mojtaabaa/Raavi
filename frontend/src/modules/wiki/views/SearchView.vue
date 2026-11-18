<script setup lang="ts">
import { ref, watch, computed } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { useI18n } from 'vue-i18n'
import InputText from 'primevue/inputtext'
import Button from 'primevue/button'
import ProgressSpinner from 'primevue/progressspinner'
import Select from 'primevue/select'
import { wikiApi, type WikiSearchHit } from '@/core/api/wiki'
import { errorMessage } from '@/core/api/errors'

const { t, te } = useI18n()
const route = useRoute()
const router = useRouter()

const q = ref(typeof route.query.q === 'string' ? route.query.q : '')
const selectedSpaces = ref<string[]>(
  Array.isArray(route.query.spaces)
    ? (route.query.spaces as string[])
    : typeof route.query.spaces === 'string'
      ? [route.query.spaces]
      : []
)

// Facets
const facetContentType = ref<string>('')
const facetLabels = ref<string>('')
const facetUpdatedAfter = ref<string>('')
const facetUpdatedBefore = ref<string>('')
const showFacets = ref(false)

const contentTypeOptions = [
  { label: t('search.facets.allTypes', 'All types'), value: '' },
  { label: t('search.facets.page', 'Page'), value: 'page' },
  { label: t('search.facets.blogpost', 'Blog post'), value: 'blogpost' },
]

const hits = ref<WikiSearchHit[]>([])
const total = ref(0)
const page = ref(1)
const pageSize = 20
const loading = ref(false)
const error = ref<string | null>(null)

function buildFacets() {
  const labels = facetLabels.value.split(',').map(s => s.trim()).filter(Boolean)
  if (!facetContentType.value && !labels.length && !facetUpdatedAfter.value && !facetUpdatedBefore.value) {
    return undefined
  }
  return {
    contentType: facetContentType.value || undefined,
    labels: labels.length ? labels : undefined,
    updatedAfter: facetUpdatedAfter.value || undefined,
    updatedBefore: facetUpdatedBefore.value || undefined,
  }
}

async function doSearch() {
  if (!q.value.trim()) {
    hits.value = []
    total.value = 0
    return
  }
  loading.value = true
  error.value = null
  try {
    const result = await wikiApi.search(q.value.trim(), selectedSpaces.value.length ? selectedSpaces.value : undefined, page.value, pageSize, buildFacets())
    hits.value = result.hits
    total.value = result.total
  } catch (e) {
    error.value = errorMessage(e, t, te)
  } finally {
    loading.value = false
  }
}

function submit() {
  page.value = 1
  router.replace({ query: { q: q.value || undefined, spaces: selectedSpaces.value.length ? selectedSpaces.value : undefined } })
  doSearch()
}

function goTo(hit: WikiSearchHit) {
  router.push(`/spaces/${hit.spaceKey}/pages/${hit.contentId}`)
}

const totalPages = computed(() => Math.ceil(total.value / pageSize))

function prevPage() {
  if (page.value > 1) { page.value--; doSearch() }
}
function nextPage() {
  if (page.value < totalPages.value) { page.value++; doSearch() }
}

watch(() => route.query.q, v => {
  q.value = typeof v === 'string' ? v : ''
  page.value = 1
  if (q.value) doSearch()
})

if (q.value) doSearch()
</script>

<template>
  <div class="search-view p-4 max-w-3xl mx-auto">
    <h1 class="text-2xl font-semibold mb-4">{{ t('search.title', 'Full-Text Search') }}</h1>

    <form class="flex gap-2 mb-2" @submit.prevent="submit">
      <InputText
        v-model="q"
        :placeholder="t('search.placeholder', 'Search pages…')"
        class="flex-1"
        autofocus
      />
      <Button type="submit" :label="t('search.btn', 'Search')" icon="pi pi-search" />
      <Button type="button" icon="pi pi-filter" text :class="showFacets ? 'p-button-info' : ''" :title="t('search.facets.toggle', 'Filters')" @click="showFacets = !showFacets" />
    </form>

    <div v-if="showFacets" class="facet-panel mb-4">
      <label>{{ t('search.facets.type', 'Content type') }}</label>
      <Select v-model="facetContentType" :options="contentTypeOptions" option-label="label" option-value="value" class="facet-select" />
      <label>{{ t('search.facets.labels', 'Labels (comma-separated)') }}</label>
      <InputText v-model="facetLabels" :placeholder="t('search.facets.labelsPlaceholder', 'e.g. frontend,api')" class="facet-input" />
      <label>{{ t('search.facets.updatedAfter', 'Updated after') }}</label>
      <InputText v-model="facetUpdatedAfter" type="date" class="facet-input" />
      <label>{{ t('search.facets.updatedBefore', 'Updated before') }}</label>
      <InputText v-model="facetUpdatedBefore" type="date" class="facet-input" />
    </div>

    <div v-if="loading" class="flex justify-center py-8">
      <ProgressSpinner style="width:40px;height:40px" />
    </div>

    <div v-else-if="error" class="text-red-500 py-4">{{ error }}</div>

    <div v-else-if="hits.length === 0 && q" class="text-muted py-4">
      {{ t('search.noResults', 'No results found.') }}
    </div>

    <div v-else>
      <p v-if="total > 0" class="text-sm text-muted mb-3">
        {{ total }} {{ t('search.results', 'results') }}
      </p>

      <ul class="space-y-2">
        <li
          v-for="hit in hits"
          :key="hit.contentId"
          class="border rounded p-3 hover:bg-surface-50 cursor-pointer transition-colors"
          @click="goTo(hit)"
        >
          <div class="font-medium">{{ hit.title }}</div>
          <div class="text-sm text-muted">{{ hit.spaceKey }}</div>
        </li>
      </ul>

      <div v-if="totalPages > 1" class="flex items-center gap-3 mt-4">
        <Button icon="pi pi-chevron-left" text :disabled="page === 1" @click="prevPage" />
        <span class="text-sm">{{ page }} / {{ totalPages }}</span>
        <Button icon="pi pi-chevron-right" text :disabled="page >= totalPages" @click="nextPage" />
      </div>
    </div>
  </div>
</template>

<style scoped>
.facet-panel { display: grid; grid-template-columns: max-content 1fr; gap: 0.5rem 1rem; align-items: center; padding: 0.75rem 1rem; background: var(--raavi-surface); border: 1px solid var(--raavi-border); border-radius: var(--raavi-radius-md); }
.facet-select, .facet-input { width: 100%; }
</style>
