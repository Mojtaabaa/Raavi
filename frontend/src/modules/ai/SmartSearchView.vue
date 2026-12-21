<script setup lang="ts">
import { computed, onBeforeUnmount, onMounted, ref, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import { useRoute, useRouter } from 'vue-router'
import Button from 'primevue/button'
import Dialog from 'primevue/dialog'
import InputText from 'primevue/inputtext'
import { useToast } from 'primevue/usetoast'
import ErrorHelp from '@/app/ErrorHelp.vue'
import { aiApi, type AskAnswer, type SearchHit, type TaskSearchHit } from '@/core/api/ai'
import { ApiError } from '@/core/api/http'
import { errorMessage } from '@/core/api/errors'
import { wikiApi, type SpaceSummary } from '@/core/api/wiki'
import { normalizeSearchText } from '@/core/runtime/textNormalize'
import { useAuthStore } from '@/stores/auth'
import { storeToRefs } from 'pinia'
import AiHandoffDialog from '@/modules/handoff/components/AiHandoffDialog.vue'
import { askAnswerToHandoffText, searchHitsToHandoffText } from '@/modules/handoff/services/contentPrep'
import { savedSearchesApi, type SavedSearchDto, type SavedSearchQuery } from '@/core/api/savedSearches'
import TaskCategoryPicker from '@/modules/tasks/TaskCategoryPicker.vue'

/**
 * Smart search: finds passages by words (and by meaning when the workspace has an embedding model) among the pages the person may read,
 * and — when AI is on — answers a question from those pages with numbered sources. Everything shown has passed the person's own permissions.
 */
const { t, te } = useI18n()
const route = useRoute()
const router = useRouter()
const toast = useToast()
const { me } = storeToRefs(useAuthStore())

const mode = ref<'search' | 'ask'>(route.query.mode === 'ask' ? 'ask' : 'search')
const q = ref(typeof route.query.q === 'string' ? route.query.q : '')
const space = ref(typeof route.query.space === 'string' ? route.query.space : '')
const labelFilter = ref(typeof route.query.tags === 'string' ? route.query.tags : '')
const tagMode = ref<'any' | 'all'>(route.query.tagMode === 'all' ? 'all' : 'any')
const includeDescendants = ref(route.query.includeDescendants === 'true')
const classification = ref(typeof route.query.classification === 'string' ? route.query.classification : '')
const lifecycleStatus = ref(typeof route.query.lifecycle === 'string' ? route.query.lifecycle : '')
const reviewDue = ref(route.query.reviewDue === 'true')
const relationshipType = ref(typeof route.query.relationshipType === 'string' ? route.query.relationshipType : '')
const ownedByMe = ref(route.query.ownedByMe === 'true')
const reviewOwnerMe = ref(route.query.reviewOwnerMe === 'true')
type SearchHitScope = 'all' | 'pages' | 'tasks'
function parseSearchScope(raw: unknown): SearchHitScope {
  const s = typeof raw === 'string' ? raw.trim().toLowerCase() : ''
  if (s === 'pages' || s === 'page') return 'pages'
  if (s === 'tasks' || s === 'task') return 'tasks'
  return 'all'
}
const searchScope = ref<SearchHitScope>(parseSearchScope(route.query.scope))
const taskCategoryId = ref<string | null>(typeof route.query.taskCategory === 'string' ? route.query.taskCategory : null)
const spaces = ref<SpaceSummary[]>([])
const aiAvailable = ref(false)
const hits = ref<SearchHit[]>([])
const taskHits = ref<TaskSearchHit[]>([])
const searchMode = ref<'keyword' | 'hybrid' | null>(null)
const answer = ref<AskAnswer | null>(null)
const activeSource = ref<number | null>(null)
const busy = ref(false)
const searched = ref(false)
const error = ref<unknown>(null)
const input = ref<HTMLInputElement | null>(null)
const handoffOpen = ref(false)
const handoffBody = ref('')
const filtersOpen = ref(false)
const savedList = ref<SavedSearchDto[]>([])
const selectedSavedId = ref('')
const saveOpen = ref(false)
const saveName = ref('')
const saveBusy = ref(false)

const activeFilterChips = computed(() => {
  const chips: { key: string; label: string }[] = []
  if (space.value) {
    const name = spaces.value.find((s) => s.key === space.value)?.name ?? space.value
    chips.push({ key: 'space', label: `${t('smartSearch.inSpace')}: ${name}` })
  }
  if (labelFilter.value.trim()) chips.push({ key: 'tags', label: `${t('smartSearch.tags')}: ${labelFilter.value.trim()}` })
  if (classification.value) chips.push({ key: 'classification', label: classification.value })
  if (lifecycleStatus.value) chips.push({ key: 'lifecycle', label: lifecycleStatus.value })
  if (relationshipType.value) chips.push({ key: 'relationshipType', label: relationshipType.value })
  if (reviewDue.value) chips.push({ key: 'reviewDue', label: t('smartSearch.reviewDueOnly') })
  if (ownedByMe.value) chips.push({ key: 'ownedByMe', label: t('smartSearch.ownedByMe') })
  if (reviewOwnerMe.value) chips.push({ key: 'reviewOwnerMe', label: t('smartSearch.reviewOwnerMe') })
  if (searchScope.value !== 'all') {
    chips.push({
      key: 'scope',
      label:
        searchScope.value === 'tasks'
          ? t('smartSearch.scopeTasks')
          : t('smartSearch.scopePages'),
    })
  }
  if (taskCategoryId.value) chips.push({ key: 'taskCategory', label: t('smartSearch.taskCategoryFilter') })
  return chips
})

function clearFilterChip(key: string) {
  switch (key) {
    case 'space': space.value = ''; break
    case 'tags': labelFilter.value = ''; break
    case 'classification': classification.value = ''; break
    case 'lifecycle': lifecycleStatus.value = ''; break
    case 'relationshipType': relationshipType.value = ''; break
    case 'reviewDue': reviewDue.value = false; break
    case 'ownedByMe': ownedByMe.value = false; break
    case 'reviewOwnerMe': reviewOwnerMe.value = false; break
    case 'scope': searchScope.value = 'all'; break
    case 'taskCategory': taskCategoryId.value = null; break
  }
  if (mode.value === 'search' && (q.value.trim().length >= 2 || labelFilter.value.trim())) void run()
}

const spaceFacets = computed(() => {
  const map = new Map<string, { key: string; name: string; count: number }>()
  for (const h of hits.value) {
    const name = spaces.value.find((s) => s.key === h.spaceKey)?.name ?? h.spaceKey
    const row = map.get(h.spaceKey) ?? { key: h.spaceKey, name, count: 0 }
    row.count += 1
    map.set(h.spaceKey, row)
  }
  return [...map.values()].sort((a, b) => b.count - a.count)
})

function toggleSpaceFacet(key: string) {
  space.value = space.value === key ? '' : key
}

function snapshotQuery(): SavedSearchQuery {
  return {
    mode: mode.value,
    q: q.value.trim(),
    space: space.value || null,
    tags: labelFilter.value.trim() || null,
    tagMode: tagMode.value,
    includeDescendants: includeDescendants.value,
    classification: classification.value || null,
    lifecycle: lifecycleStatus.value || null,
    reviewDue: reviewDue.value,
    relationshipType: relationshipType.value || null,
    ownedByMe: ownedByMe.value,
    reviewOwnerMe: reviewOwnerMe.value,
    scope: searchScope.value === 'all' ? undefined : searchScope.value,
    taskCategory: taskCategoryId.value,
  }
}

const canSaveQuery = computed(() => {
  const s = snapshotQuery()
  const has =
    (s.q?.length ?? 0) >= 2
    || !!s.space
    || !!s.tags
    || !!s.classification
    || !!s.lifecycle
    || !!s.relationshipType
    || s.reviewDue
    || s.ownedByMe
    || s.reviewOwnerMe
    || !!s.taskCategory
    || (s.scope && s.scope !== 'all')
  if (!has) return false
  if (s.mode === 'ask') return (s.q?.length ?? 0) >= 2
  return true
})

function applyQuery(query: SavedSearchQuery) {
  mode.value = query.mode === 'ask' && aiAvailable.value ? 'ask' : 'search'
  q.value = query.q ?? ''
  space.value = query.space ?? ''
  labelFilter.value = query.tags ?? ''
  tagMode.value = query.tagMode === 'all' ? 'all' : 'any'
  includeDescendants.value = !!query.includeDescendants
  classification.value = query.classification ?? ''
  lifecycleStatus.value = query.lifecycle ?? ''
  reviewDue.value = !!query.reviewDue
  relationshipType.value = query.relationshipType ?? ''
  ownedByMe.value = !!query.ownedByMe
  reviewOwnerMe.value = !!query.reviewOwnerMe
  searchScope.value = parseSearchScope(query.scope ?? 'all')
  taskCategoryId.value = query.taskCategory ?? null
  filtersOpen.value = !!(query.space || query.tags || query.classification || query.lifecycle || query.relationshipType || query.reviewDue || query.ownedByMe || query.reviewOwnerMe || query.taskCategory)
  if (canSaveQuery.value) void run()
}

function openSaveSearch() {
  if (!canSaveQuery.value) return
  const existing = savedList.value.find((s) => s.id === selectedSavedId.value)
  saveName.value = existing?.name ?? ''
  saveOpen.value = true
}

async function confirmSaveSearch() {
  const name = saveName.value.trim()
  if (!name || !canSaveQuery.value) return
  saveBusy.value = true
  try {
    const row = await savedSearchesApi.put({
      id: selectedSavedId.value || null,
      name,
      query: snapshotQuery(),
    })
    const ix = savedList.value.findIndex((s) => s.id === row.id)
    if (ix >= 0) savedList.value[ix] = row
    else savedList.value = [...savedList.value, row].sort((a, b) => a.name.localeCompare(b.name))
    selectedSavedId.value = row.id
    saveOpen.value = false
    toast.add({ severity: 'success', summary: t('smartSearch.savedOk'), life: 3000 })
  } catch (e) {
    toast.add({ severity: 'error', summary: errorMessage(e, t, te), life: 6000 })
  } finally {
    saveBusy.value = false
  }
}

function onPickSaved() {
  const row = savedList.value.find((s) => s.id === selectedSavedId.value)
  if (!row) return
  applyQuery(row.query)
}

async function deleteSavedSearch() {
  const id = selectedSavedId.value
  if (!id) return
  try {
    await savedSearchesApi.remove(id)
    savedList.value = savedList.value.filter((s) => s.id !== id)
    selectedSavedId.value = ''
    toast.add({ severity: 'success', summary: t('smartSearch.deletedOk'), life: 3000 })
  } catch (e) {
    toast.add({ severity: 'error', summary: errorMessage(e, t, te), life: 6000 })
  }
}

function openSearchHandoff() {
  const query = q.value.trim()
  if (!query) return
  if (mode.value === 'ask' && answer.value) {
    handoffBody.value = askAnswerToHandoffText(
      query,
      answer.value.text,
      answer.value.sources.map((s) => ({ number: s.number, title: s.title, spaceKey: s.spaceKey, snippet: s.snippet })),
    )
  } else if (hits.value.length) {
    handoffBody.value = searchHitsToHandoffText(
      query,
      hits.value.map((h) => ({ title: h.title, spaceKey: h.spaceKey, snippet: h.snippet })),
    )
  } else return
  handoffOpen.value = true
}

const canHandoffSearch = computed(
  () => searched.value && !busy.value && (hits.value.length > 0 || (mode.value === 'ask' && !!answer.value?.text.trim())),
)

const tokens = computed(() => [...normalizeSearchText(q.value).matchAll(/[\p{L}\p{N}]{2,}/gu)].map((m) => m[0]).slice(0, 8))

/**
 * Marks the query words in a passage. The words are looked for in the FOLDED text (so کتاب finds كتاب, ۱۴۰۵ finds 1405) and the marks go on the
 * original characters; this lines up as long as folding keeps the length (it does, except for text with diacritics: then nothing is marked).
 * Built from text pieces, never from HTML, so page text cannot inject markup.
 */
function parts(text: string): { text: string; hit: boolean }[] {
  const folded = normalizeSearchText(text)
  if (tokens.value.length === 0 || folded.length !== text.length) return [{ text, hit: false }]
  const re = new RegExp(tokens.value.map((x) => x.replace(/[.*+?^${'$'}{}()|[\]\\]/g, '\\$&')).join('|'), 'gu')
  const out: { text: string; hit: boolean }[] = []
  let last = 0
  for (const m of folded.matchAll(re)) {
    if (m.index === undefined || m[0].length === 0) continue
    if (m.index > last) out.push({ text: text.slice(last, m.index), hit: false })
    out.push({ text: text.slice(m.index, m.index + m[0].length), hit: true })
    last = m.index + m[0].length
  }
  if (last < text.length) out.push({ text: text.slice(last), hit: false })
  return out.length ? out : [{ text, hit: false }]
}

let seq = 0
async function run() {
  const text = q.value.trim()
  const tags = labelFilter.value.trim()
  error.value = null
  if (text.length < 2 && !(mode.value === 'search' && tags)) return
  const mine = ++seq
  busy.value = true
  void router.replace({
    query: {
      ...(text ? { q: text } : {}),
      mode: mode.value,
      ...(space.value ? { space: space.value } : {}),
      ...(labelFilter.value.trim() ? { tags: labelFilter.value.trim(), tagMode: tagMode.value, ...(includeDescendants.value ? { includeDescendants: 'true' } : {}) } : {}),
      ...(classification.value ? { classification: classification.value } : {}),
      ...(lifecycleStatus.value ? { lifecycle: lifecycleStatus.value } : {}),
      ...(reviewDue.value ? { reviewDue: 'true' } : {}),
      ...(relationshipType.value ? { relationshipType: relationshipType.value } : {}),
      ...(ownedByMe.value ? { ownedByMe: 'true' } : {}),
      ...(reviewOwnerMe.value ? { reviewOwnerMe: 'true' } : {}),
      ...(searchScope.value !== 'all' ? { scope: searchScope.value } : {}),
      ...(taskCategoryId.value ? { taskCategory: taskCategoryId.value } : {}),
    },
  })
  try {
    if (mode.value === 'search' && text.length < 2 && tags) {
      const labeled = await wikiApi.labelSearch({
        tags,
        tagMode: tagMode.value,
        includeDescendants: includeDescendants.value,
        spaceKey: space.value || undefined,
        take: 100,
      })
      if (mine !== seq) return
      taskHits.value = []
      hits.value = labeled.items.map((i) => ({
        contentId: i.id,
        title: i.title,
        spaceKey: i.spaceKey,
        snippet: '',
        score: 0,
        semantic: false,
      }))
      searchMode.value = 'keyword'
      answer.value = null
      searched.value = true
      return
    }

    if (mode.value === 'search') {
      const r = await aiApi.search(text, {
        space: space.value || undefined,
        scope: searchScope.value,
        taskCategory: taskCategoryId.value || undefined,
        classification: classification.value || undefined,
        lifecycleStatus: lifecycleStatus.value || undefined,
        reviewDue: reviewDue.value ? true : undefined,
        relationshipType: relationshipType.value || undefined,
        ownerUserId: ownedByMe.value && me.value?.id ? me.value.id : undefined,
        reviewOwnerUserId: reviewOwnerMe.value && me.value?.id ? me.value.id : undefined,
      })
      if (mine !== seq) return
      let next = r.hits
      if (tags) {
        const labeled = await wikiApi.labelSearch({
          tags,
          tagMode: tagMode.value,
          includeDescendants: includeDescendants.value,
          spaceKey: space.value || undefined,
          take: 100,
        }).catch(() => ({ items: [], total: 0 }))
        const allow = new Set(labeled.items.map((i) => i.id))
        next = next.filter((h) => allow.has(h.contentId))
      }
      hits.value = next
      taskHits.value = r.tasks
      searchMode.value = r.mode
      answer.value = null
    } else {
      const r = await aiApi.askWiki(text, space.value || undefined)
      if (mine !== seq) return
      answer.value = r
      activeSource.value = null
      hits.value = []
      taskHits.value = []
    }
    searched.value = true
  } catch (e) {
    if (mine === seq) {
      error.value = e
      searched.value = true
      if (mode.value === 'search') {
        hits.value = []
        taskHits.value = []
      }
      else {
        answer.value = null
        activeSource.value = null
      }
    }
  } finally {
    if (mine === seq) busy.value = false
  }
}

let timer: ReturnType<typeof setTimeout> | undefined
watch(q, () => {
  if (mode.value !== 'search') return
  clearTimeout(timer)
  timer = setTimeout(run, 350)
})
watch([mode, space, searchScope, taskCategoryId, classification, lifecycleStatus, relationshipType, reviewDue, ownedByMe, reviewOwnerMe], () => {
  answer.value = null
  activeSource.value = null
  hits.value = []
  searched.value = false
  if (q.value.trim().length >= 2 && mode.value === 'search') void run()
})
onBeforeUnmount(() => clearTimeout(timer))

function applyRouteQuery(query: typeof route.query) {
  if (typeof query.q === 'string') q.value = query.q
  if (typeof query.space === 'string') space.value = query.space
  searchScope.value = parseSearchScope(query.scope)
  taskCategoryId.value = typeof query.taskCategory === 'string' ? query.taskCategory : null
  if (taskCategoryId.value || searchScope.value !== 'all') filtersOpen.value = true
}

onMounted(async () => {
  applyRouteQuery(route.query)
  input.value?.focus()
  aiAvailable.value = (await aiApi.status().catch(() => ({ available: false }))).available
  if (!aiAvailable.value && mode.value === 'ask') mode.value = 'search'
  spaces.value = await wikiApi.spaces().catch(() => [])
  savedList.value = await savedSearchesApi.list().catch(() => [])
  if (canSaveQuery.value) void run()
})

watch(
  () => route.query,
  (query) => {
    applyRouteQuery(query)
    if (mode.value === 'search' && q.value.trim().length >= 2) void run()
  },
)

const known = computed(() => (error.value instanceof ApiError ? errorMessage(error.value, t, te) : error.value ? t('errors.generic') : ''))
const pageLink = (h: { contentId: string; spaceKey: string }) => ({ name: 'page', params: { key: h.spaceKey, id: h.contentId } })
const sourceLink = (s: NonNullable<AskAnswer['sources']>[number]) =>
  s.taskId ? { name: 'tasks', query: { task: s.taskId } } : pageLink(s)
const sourceByNumber = computed(() => {
  const map = new Map<number, NonNullable<AskAnswer['sources']>[number]>()
  for (const s of answer.value?.sources ?? []) map.set(s.number, s)
  return map
})
const anyCited = computed(() => (answer.value?.sources ?? []).some((s) => s.cited))

/** [n] becomes a cite control only when that number exists in the returned sources (EKOS-10). */
function answerParts(text: string): { text: string; n?: number }[] {
  const max = answer.value?.sources.length ?? 0
  return text.split(/(\[\d{1,2}\])/g).filter(Boolean).map((p) => {
    const m = /^\[(\d{1,2})\]$/.exec(p)
    if (!m) return { text: p }
    const n = Number(m[1])
    return n >= 1 && n <= max && sourceByNumber.value.has(n) ? { text: p, n } : { text: p }
  })
}

function focusSource(n: number, ev?: Event) {
  ev?.preventDefault()
  activeSource.value = n
  const el = document.getElementById(`source-${n}`)
  el?.scrollIntoView({ behavior: 'smooth', block: 'nearest' })
  el?.querySelector<HTMLElement>('a')?.focus({ preventScroll: true })
}

const classicWikiSearchQuery = computed(() => {
  const query: Record<string, string> = {}
  if (q.value.trim()) query.q = q.value.trim()
  if (space.value) query.spaces = space.value
  if (taskCategoryId.value) query.taskCategory = taskCategoryId.value
  return query
})
</script>

<template>
  <section class="page smart" data-testid="smart-search">
    <header class="head">
      <h1>{{ t('smartSearch.title') }}</h1>
      <p class="muted">{{ t('smartSearch.intro') }}</p>
      <p class="cross muted small">
        <RouterLink :to="{ name: 'wiki-search', query: classicWikiSearchQuery }" data-testid="smart-to-classic">
          {{ t('smartSearch.classicSearch') }}
        </RouterLink>
        · {{ t('smartSearch.classicHint') }}
      </p>
    </header>

    <div class="saved-row">
      <label class="saved-pick">
        <span class="sr-only">{{ t('smartSearch.savedPick') }}</span>
        <select v-model="selectedSavedId" data-testid="smart-saved-pick" @change="onPickSaved">
          <option value="">{{ t('smartSearch.savedNone') }}</option>
          <option v-for="s in savedList" :key="s.id" :value="s.id">{{ s.name }}</option>
        </select>
      </label>
      <Button
        type="button"
        text
        size="small"
        icon="pi pi-save"
        :label="t('smartSearch.saveSearch')"
        :disabled="!canSaveQuery"
        data-testid="smart-save-search"
        @click="openSaveSearch"
      />
      <Button
        v-if="selectedSavedId"
        type="button"
        text
        size="small"
        severity="danger"
        icon="pi pi-trash"
        :aria-label="t('smartSearch.deleteSaved')"
        data-testid="smart-delete-saved"
        @click="deleteSavedSearch"
      />
    </div>

    <div v-if="mode === 'search' && activeFilterChips.length" class="filter-chips" data-testid="smart-active-filters">
      <span class="muted small">{{ t('smartSearch.activeFilters') }}</span>
      <button
        v-for="c in activeFilterChips"
        :key="c.key"
        type="button"
        class="filter-chip"
        :data-testid="`smart-filter-chip-${c.key}`"
        @click="clearFilterChip(c.key)"
      >
        {{ c.label }} <span aria-hidden="true">×</span>
      </button>
    </div>

    <form class="bar" role="search" @submit.prevent="run">
      <div class="seg" role="group" :aria-label="t('smartSearch.mode')">
        <button type="button" :class="{ on: mode === 'search' }" :aria-pressed="mode === 'search'" data-testid="mode-search" @click="mode = 'search'"><i class="pi pi-search" aria-hidden="true" /> {{ t('smartSearch.search') }}</button>
        <button type="button" :class="{ on: mode === 'ask' }" :aria-pressed="mode === 'ask'" :disabled="!aiAvailable" :title="aiAvailable ? undefined : t('smartSearch.askOff')" data-testid="mode-ask" @click="mode = 'ask'"><i class="pi pi-sparkles" aria-hidden="true" /> {{ t('smartSearch.ask') }}</button>
      </div>
      <input ref="input" v-model="q" type="search" class="q" maxlength="200" :placeholder="mode === 'ask' ? t('smartSearch.askPlaceholder') : t('smartSearch.placeholder')" :aria-label="t('smartSearch.title')" dir="auto" data-testid="smart-q" />
      <Button
        v-if="mode === 'search'"
        type="button"
        icon="pi pi-filter"
        text
        :class="{ on: filtersOpen }"
        :aria-label="t('smartSearch.toggleFilters')"
        :title="t('smartSearch.advancedFilters')"
        data-testid="smart-filters-toggle"
        @click="filtersOpen = !filtersOpen"
      />
      <template v-if="mode !== 'search' || filtersOpen">
        <select v-model="space" :aria-label="t('smartSearch.inSpace')" data-testid="smart-space">
          <option value="">{{ t('smartSearch.allSpaces') }}</option>
          <option v-for="s in spaces" :key="s.key" :value="s.key">{{ s.name }}</option>
        </select>
        <input v-if="mode === 'search'" v-model="labelFilter" type="text" class="tags" maxlength="200" :placeholder="t('smartSearch.tagsPlaceholder')" :aria-label="t('smartSearch.tags')" dir="ltr" data-testid="smart-tags" />
        <select v-if="mode === 'search' && labelFilter.trim()" v-model="tagMode" :aria-label="t('wiki.labels.matchAny')" data-testid="smart-tag-mode">
          <option value="any">{{ t('wiki.labels.matchAny') }}</option>
          <option value="all">{{ t('wiki.labels.matchAll') }}</option>
        </select>
        <label v-if="mode === 'search' && labelFilter.trim()" class="desc">
          <input v-model="includeDescendants" type="checkbox" data-testid="smart-descendants" />
          {{ t('wiki.labels.includeDescendants') }}
        </label>
        <select v-if="mode === 'search'" v-model="classification" :aria-label="t('wiki.governance.classification')" data-testid="smart-class">
          <option value="">{{ t('smartSearch.anyClassification') }}</option>
          <option v-for="c in ['Public', 'Internal', 'Confidential', 'Restricted']" :key="c" :value="c">{{ t(`wiki.governance.class.${c}`) }}</option>
        </select>
        <select v-if="mode === 'search'" v-model="lifecycleStatus" :aria-label="t('wiki.governance.lifecycle')" data-testid="smart-life">
          <option value="">{{ t('smartSearch.anyLifecycle') }}</option>
          <option v-for="c in ['Draft', 'Current', 'InReview', 'Approved', 'Archived', 'Expired']" :key="c" :value="c">{{ t(`wiki.governance.life.${c}`) }}</option>
        </select>
        <select v-if="mode === 'search'" v-model="relationshipType" :aria-label="t('wiki.relationships.type')" data-testid="smart-rel">
          <option value="">{{ t('smartSearch.anyRelationship') }}</option>
          <option v-for="c in ['RelatedTo', 'References', 'DependsOn', 'Documents', 'Implements', 'Supersedes']" :key="c" :value="c">{{ t(`wiki.relationships.types.${c}`) }}</option>
        </select>
        <label v-if="mode === 'search'" class="desc">
          <input v-model="reviewDue" type="checkbox" data-testid="smart-review-due" />
          {{ t('smartSearch.reviewDueOnly') }}
        </label>
        <label v-if="mode === 'search'" class="desc">
          <input v-model="ownedByMe" type="checkbox" data-testid="smart-owned-by-me" />
          {{ t('smartSearch.ownedByMe') }}
        </label>
        <label v-if="mode === 'search'" class="desc">
          <input v-model="reviewOwnerMe" type="checkbox" data-testid="smart-review-owner-me" />
          {{ t('smartSearch.reviewOwnerMe') }}
        </label>
        <div v-if="mode === 'search'" class="task-cat-filter" data-testid="smart-task-category-wrap">
          <span class="muted small">{{ t('smartSearch.taskCategory') }}</span>
          <TaskCategoryPicker v-model="taskCategoryId" input-id="smart-task-cat" />
        </div>
      </template>
      <Button v-if="mode === 'ask'" type="submit" icon="pi pi-send" :label="t('smartSearch.send')" :loading="busy" :disabled="q.trim().length < 2" data-testid="smart-send" />
    </form>

    <div v-if="mode === 'search'" class="scope-seg" role="group" :aria-label="t('smartSearch.hitScope')">
      <button type="button" :class="{ on: searchScope === 'all' }" :aria-pressed="searchScope === 'all'" data-testid="scope-all" @click="searchScope = 'all'; if (q.trim().length >= 2) void run()">{{ t('smartSearch.scopeAll') }}</button>
      <button type="button" :class="{ on: searchScope === 'pages' }" :aria-pressed="searchScope === 'pages'" data-testid="scope-pages" @click="searchScope = 'pages'; if (q.trim().length >= 2) void run()">{{ t('smartSearch.scopePages') }}</button>
      <button type="button" :class="{ on: searchScope === 'tasks' }" :aria-pressed="searchScope === 'tasks'" data-testid="scope-tasks" @click="searchScope = 'tasks'; if (q.trim().length >= 2) void run()">{{ t('smartSearch.scopeTasks') }}</button>
    </div>

    <div v-if="mode === 'search' && spaceFacets.length > 1 && hits.length" class="facet-row">
      <span class="muted small">{{ t('smartSearch.facetSpaces') }}:</span>
      <button
        v-for="f in spaceFacets"
        :key="f.key"
        type="button"
        class="facet-chip"
        :class="{ on: space === f.key }"
        data-testid="smart-space-facet"
        @click="toggleSpaceFacet(f.key)"
      >
        <code dir="ltr">{{ f.key }}</code> ({{ f.count }})
      </button>
    </div>

    <p v-if="mode === 'search' && searchMode" class="mode muted small" data-testid="search-mode">
      <i :class="['pi', searchMode === 'hybrid' ? 'pi-sparkles' : 'pi-align-left']" aria-hidden="true" />
      {{ searchMode === 'hybrid' ? t('smartSearch.hybrid') : t('smartSearch.keyword') }}
    </p>

    <ErrorHelp v-if="error && !known" :error="error" />
    <p v-if="error" class="error" role="alert" data-testid="smart-error">{{ known }}</p>

    <div v-if="canHandoffSearch" class="handoff-row">
      <Button
        type="button"
        icon="pi pi-external-link"
        :label="t('handoff.button')"
        severity="secondary"
        outlined
        size="small"
        data-testid="search-handoff"
        @click="openSearchHandoff"
      />
      <p class="muted small">{{ t('handoff.searchHint') }}</p>
    </div>

    <!-- Answer -->
    <article v-if="answer" class="answer" aria-live="polite" data-testid="answer">
      <p class="text" dir="auto">
        <template v-for="(p, i) in answerParts(answer.text)" :key="i">
          <a
            v-if="p.n"
            :href="`#source-${p.n}`"
            class="cite"
            :aria-label="t('smartSearch.jumpToSource', { n: p.n })"
            data-testid="cite"
            @click="focusSource(p.n!, $event)"
          >{{ p.text }}</a>
          <template v-else>{{ p.text }}</template>
        </template>
      </p>
      <p class="muted small"><i class="pi pi-info-circle" aria-hidden="true" /> {{ t('smartSearch.check') }}</p>
      <p v-if="answer.sources.length && !anyCited" class="muted small" data-testid="uncited-note">{{ t('smartSearch.uncitedNote') }}</p>
      <h2>{{ t('smartSearch.sources') }}</h2>
      <ol class="sources">
        <li
          v-for="s in answer.sources"
          :id="`source-${s.number}`"
          :key="s.taskId ?? s.contentId"
          :class="{ active: activeSource === s.number, cited: s.cited, uncited: s.cited === false }"
          :data-testid="`source-${s.number}`"
        >
          <span class="num" aria-hidden="true">[{{ s.number }}]</span>
          <RouterLink :to="sourceLink(s)" dir="auto">{{ s.title }}</RouterLink>
          <span class="space"><code dir="ltr">{{ s.spaceKey }}</code></span>
          <span v-if="s.cited" class="badge" data-testid="cited-badge">{{ t('smartSearch.cited') }}</span>
          <span v-else class="badge muted-badge">{{ t('smartSearch.notCited') }}</span>
          <p class="snippet" dir="auto">{{ s.snippet }}</p>
        </li>
      </ol>
    </article>

    <!-- Results -->
    <section v-if="taskHits.length" class="task-hits" data-testid="task-hits">
      <h2 class="task-hits-title">{{ t('smartSearch.tasks') }}</h2>
      <ul class="hits">
        <li v-for="th in taskHits" :key="th.taskId" class="hit">
          <RouterLink
            :to="{ name: 'space-tasks', params: { spaceKey: th.spaceKey }, query: { task: th.taskId } }"
            class="title"
            dir="auto"
          >
            {{ th.displayNumber }} — {{ th.title }}
          </RouterLink>
          <span class="space"><code dir="ltr">{{ th.spaceKey }}</code></span>
          <p v-if="th.snippet" class="snippet" dir="auto">{{ th.snippet }}</p>
        </li>
      </ul>
    </section>

    <ul v-if="hits.length" class="hits" data-testid="hits">
      <li v-for="h in hits" :key="h.contentId" class="hit">
        <RouterLink :to="pageLink(h)" class="title" dir="auto" data-testid="hit">{{ h.title }}</RouterLink>
        <span class="space"><code dir="ltr">{{ h.spaceKey }}</code></span>
        <span v-if="h.semantic" class="sem" :title="t('smartSearch.semanticHelp')"><i class="pi pi-sparkles" aria-hidden="true" /></span>
        <p class="snippet" dir="auto"><template v-for="(p, i) in parts(h.snippet)" :key="i"><mark v-if="p.hit">{{ p.text }}</mark><template v-else>{{ p.text }}</template></template></p>
      </li>
    </ul>
    <p
      v-else-if="searched && !busy && !error && mode === 'search' && !hits.length && !taskHits.length"
      class="empty muted"
      data-testid="no-hits"
    >
      {{ t('smartSearch.none') }}
    </p>
    <p v-else-if="!searched && !busy" class="tip muted">{{ t('smartSearch.tip') }}</p>

    <Dialog v-model:visible="saveOpen" modal :header="t('smartSearch.saveSearch')" :style="{ inlineSize: 'min(22rem, 95vw)' }">
      <form class="save-form" @submit.prevent="confirmSaveSearch">
        <label>
          <span>{{ t('smartSearch.savedName') }}</span>
          <InputText v-model="saveName" maxlength="80" class="w-full" data-testid="smart-saved-name" :aria-label="t('smartSearch.savedName')" />
        </label>
        <div class="save-actions">
          <Button type="button" text :label="t('common.cancel')" @click="saveOpen = false" />
          <Button type="submit" icon="pi pi-save" :label="t('common.save')" :loading="saveBusy" :disabled="!saveName.trim()" />
        </div>
      </form>
    </Dialog>

    <AiHandoffDialog
      v-model:visible="handoffOpen"
      :modes="['custom']"
      :content-title="t('handoff.searchSource', { query: q.trim() })"
      :get-content="() => handoffBody"
    />
  </section>
</template>

<style scoped>
.smart { max-inline-size: 56rem; margin-inline: auto; display: grid; gap: var(--raavi-space-3); }
h1 { margin: 0; font-size: 1.4rem; }
h2 { margin: var(--raavi-space-3) 0 var(--raavi-space-1); font-size: 0.95rem; }
.head p { margin: 4px 0 0; }
.bar { display: flex; gap: var(--raavi-space-2); flex-wrap: wrap; align-items: center; }
.seg { display: inline-flex; border: 1px solid var(--raavi-border); border-radius: var(--raavi-radius-sm); overflow: hidden; }
.seg button { font: inherit; border: 0; background: transparent; color: var(--raavi-text-muted); padding: 0.4rem 0.9rem; cursor: pointer; display: inline-flex; gap: 6px; align-items: center; }
.seg button.on { background: var(--p-primary-color); color: var(--p-primary-contrast-color, #fff); }
.seg button:disabled { opacity: 0.45; cursor: not-allowed; }
.q { flex: 1; min-inline-size: 14rem; font: inherit; padding: 0.5rem 0.75rem; border: 1px solid var(--raavi-border); border-radius: var(--raavi-radius-sm); background: var(--raavi-surface); color: inherit; }
.tags { min-inline-size: 12rem; font: inherit; padding: 0.5rem 0.75rem; border: 1px solid var(--raavi-border); border-radius: var(--raavi-radius-sm); background: var(--raavi-surface); color: inherit; }
.desc { display: inline-flex; align-items: center; gap: 0.35rem; font-size: 0.9rem; }
.bar select { font: inherit; padding: 0.45rem 0.5rem; border: 1px solid var(--raavi-border); border-radius: var(--raavi-radius-sm); background: var(--raavi-surface); color: inherit; max-inline-size: 12rem; }
.hits { list-style: none; margin: 0; padding: 0; display: grid; gap: var(--raavi-space-3); }
.hit { padding: var(--raavi-space-3) var(--raavi-space-4); background: var(--raavi-surface); border: 1px solid var(--raavi-border); border-radius: var(--raavi-radius-md); }
.title { font-weight: 600; font-size: 1.02rem; color: var(--p-primary-color); text-decoration: none; }
.title:hover { text-decoration: underline; }
.space { margin-inline-start: var(--raavi-space-2); }
.sem { margin-inline-start: var(--raavi-space-1); color: var(--p-primary-color); }
.snippet { margin: 4px 0 0; color: var(--raavi-text-muted); overflow-wrap: anywhere; }
mark { background: color-mix(in srgb, #f5c400 40%, transparent); color: inherit; border-radius: 2px; padding: 0 1px; }
.answer { padding: var(--raavi-space-4); background: var(--raavi-surface); border: 1px solid var(--p-primary-color); border-radius: var(--raavi-radius-md); }
.answer .text { margin: 0 0 var(--raavi-space-2); white-space: pre-wrap; line-height: 1.8; }
.cite { font-weight: 700; color: var(--p-primary-color); text-decoration: none; padding: 0 1px; border-radius: 2px; }
.cite:hover, .cite:focus-visible { outline: 2px solid var(--p-primary-color); outline-offset: 1px; }
.sources { margin: 0; padding-inline-start: 1.4rem; display: grid; gap: var(--raavi-space-2); }
.sources li { padding: var(--raavi-space-2); border-radius: var(--raavi-radius-sm); border: 1px solid transparent; }
.sources li.active { border-color: var(--p-primary-color); background: color-mix(in srgb, var(--p-primary-color) 8%, transparent); }
.sources li.uncited { opacity: 0.78; }
.sources .num { margin-inline-end: var(--raavi-space-1); font-weight: 600; color: var(--raavi-text-muted); }
.sources .badge { margin-inline-start: var(--raavi-space-2); font-size: 0.75rem; padding: 0 0.35rem; border: 1px solid var(--raavi-border); border-radius: 2px; }
.sources .muted-badge { color: var(--raavi-text-muted); }
.sources .snippet { margin: 2px 0 0; font-size: 0.88rem; }
.mode { display: flex; gap: 6px; align-items: center; margin: 0; }
.muted { color: var(--raavi-text-muted); }
.small { font-size: 0.82rem; }
.error { color: var(--raavi-danger); margin: 0; }
.empty, .tip { text-align: center; margin: var(--raavi-space-4) 0; }
.handoff-row { display: flex; flex-wrap: wrap; gap: var(--raavi-space-2); align-items: center; }
.cross { margin: 0.35rem 0 0; }
.bar .on { color: var(--p-primary-color); }
.scope-seg { display: flex; flex-wrap: wrap; gap: 0.35rem; margin-block-end: var(--raavi-space-1); }
.scope-seg button { font: inherit; font-size: 0.82rem; border: 1px solid var(--raavi-border); border-radius: var(--raavi-radius-sm); padding: 0.25rem 0.55rem; background: var(--raavi-surface); cursor: pointer; }
.scope-seg button.on { border-color: var(--p-primary-color); background: color-mix(in srgb, var(--p-primary-color) 12%, transparent); }
.task-cat-filter { display: grid; gap: 0.25rem; min-inline-size: 12rem; }
.facet-row { display: flex; flex-wrap: wrap; gap: 0.35rem 0.5rem; align-items: center; }
.facet-chip { font: inherit; font-size: 0.82rem; border: 1px solid var(--raavi-border); border-radius: 999px; padding: 0.2rem 0.6rem; background: var(--raavi-surface); cursor: pointer; }
.facet-chip.on { border-color: var(--p-primary-color); background: color-mix(in srgb, var(--p-primary-color) 12%, transparent); }
.filter-chips { display: flex; flex-wrap: wrap; gap: 0.35rem 0.5rem; align-items: center; }
.filter-chip { font: inherit; font-size: 0.82rem; border: 1px solid var(--raavi-border); border-radius: 999px; padding: 0.2rem 0.55rem; background: var(--raavi-surface); cursor: pointer; }
.filter-chip:hover { border-color: var(--p-primary-color); }
.saved-row { display: flex; flex-wrap: wrap; gap: var(--raavi-space-2); align-items: center; }
.saved-pick select { font: inherit; padding: 0.45rem 0.5rem; border: 1px solid var(--raavi-border); border-radius: var(--raavi-radius-sm); background: var(--raavi-surface); color: inherit; max-inline-size: 16rem; }
.save-form { display: grid; gap: var(--raavi-space-3); }
.save-form label { display: grid; gap: 0.35rem; }
.save-form .w-full { inline-size: 100%; }
.save-actions { display: flex; justify-content: flex-end; gap: var(--raavi-space-2); flex-wrap: wrap; }
.sr-only { position: absolute; inline-size: 1px; block-size: 1px; padding: 0; margin: -1px; overflow: hidden; clip: rect(0, 0, 0, 0); white-space: nowrap; border: 0; }
</style>
