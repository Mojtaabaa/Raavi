<script setup lang="ts">
import { ref, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import { useRoute, useRouter } from 'vue-router'
import IconField from 'primevue/iconfield'
import InputIcon from 'primevue/inputicon'
import InputText from 'primevue/inputtext'
import { publicDocsApi, type PublicSearchHit } from '@/core/api/publicDocs'

const props = defineProps<{ spaceKey: string }>()

const { t } = useI18n()
const route = useRoute()
const router = useRouter()

const query = ref('')
const hits = ref<PublicSearchHit[]>([])
const searching = ref(false)
const open = ref(false)
let timer: ReturnType<typeof setTimeout> | undefined

async function runSearch(q: string) {
  const text = q.trim()
  if (text.length < 2) {
    hits.value = []
    open.value = false
    return
  }

  searching.value = true
  try {
    const result = await publicDocsApi.search(props.spaceKey, text)
    hits.value = result.hits
    open.value = result.hits.length > 0
  } catch {
    hits.value = []
    open.value = false
  } finally {
    searching.value = false
  }
}

watch(query, (q) => {
  clearTimeout(timer)
  timer = setTimeout(() => void runSearch(q), 250)
})

watch(
  () => route.fullPath,
  () => {
    open.value = false
  },
)

function go(hit: PublicSearchHit) {
  open.value = false
  void router.push({ name: 'public-docs-page', params: { spaceKey: props.spaceKey, slug: hit.slug } })
}
</script>

<template>
  <div class="public-docs-search" data-testid="public-docs-search">
    <IconField>
      <InputIcon class="pi pi-search" />
      <InputText v-model="query" type="search" :placeholder="t('publicDocs.searchPlaceholder')" :aria-label="t('publicDocs.searchPlaceholder')" autocomplete="off" />
    </IconField>
    <ul v-if="open" class="public-docs-search__hits" role="listbox">
      <li v-for="hit in hits" :key="hit.slug" role="option">
        <button type="button" @click="go(hit)">
          <strong>{{ hit.title }}</strong>
          <span v-if="hit.snippet" class="public-docs-search__snippet">{{ hit.snippet }}</span>
        </button>
      </li>
    </ul>
    <p v-if="searching" class="public-docs-search__status">{{ t('common.loading') }}</p>
  </div>
</template>

<style scoped>
.public-docs-search { position: relative; min-inline-size: min(20rem, 100%); }
.public-docs-search__hits {
  position: absolute;
  inset-inline: 0;
  inset-block-start: calc(100% + 4px);
  z-index: 10;
  margin: 0;
  padding: 0;
  list-style: none;
  background: var(--p-content-background);
  border: 1px solid var(--p-content-border-color);
  border-radius: var(--raavi-radius-sm);
  box-shadow: var(--raavi-shadow-md);
  max-block-size: 16rem;
  overflow: auto;
}
.public-docs-search__hits button {
  display: block;
  width: 100%;
  text-align: start;
  padding: var(--raavi-space-2) var(--raavi-space-3);
  border: none;
  background: transparent;
  cursor: pointer;
}
.public-docs-search__hits button:hover { background: var(--p-highlight-background); }
.public-docs-search__snippet { display: block; color: var(--raavi-text-muted); font-size: 0.875rem; margin-block-start: 2px; }
.public-docs-search__status { margin: 0; font-size: 0.75rem; color: var(--raavi-text-muted); }
</style>
