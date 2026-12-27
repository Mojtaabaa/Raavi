<script setup lang="ts">
import { computed, onMounted, ref, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import { useRoute } from 'vue-router'
import Message from 'primevue/message'
import BrandLogo from '@/app/BrandLogo.vue'
import { ApiError } from '@/core/api/http'
import { wikiApi, type ShareLinkPage } from '@/core/api/wiki'
import { errorMessage } from '@/core/api/errors'
import { formatDate } from '@/core/i18n/locales'
import { useLocaleStore } from '@/stores/locale'
import DocumentBody from '../components/DocumentBody.vue'

/** Anonymous view of a published page opened via a time-limited share token (ADR-012). */
const route = useRoute()
const { t, te } = useI18n()
const locale = useLocaleStore()

const page = ref<ShareLinkPage | null>(null)
const notFound = ref(false)
const loadError = ref('')
const loading = ref(true)

const token = computed(() => String(route.params.token ?? ''))
const expires = computed(() =>
  page.value ? formatDate(page.value.expiresAt, locale.locale, { dateStyle: 'medium', timeStyle: 'short' }) : '',
)

async function load() {
  loading.value = true
  notFound.value = false
  loadError.value = ''
  page.value = null
  try {
    page.value = await wikiApi.resolveShareLink(token.value)
    document.title = page.value.title
  } catch (e) {
    if (e instanceof ApiError && e.status === 404) notFound.value = true
    else loadError.value = errorMessage(e, t, te)
  } finally {
    loading.value = false
  }
}

onMounted(load)
watch(token, (v, prev) => {
  if (v && v !== prev) void load()
})
</script>

<template>
  <main class="share" data-testid="share-page">
    <header class="bar">
      <BrandLogo :size="40" />
    </header>
    <p v-if="loading" class="muted">{{ t('common.loading') }}</p>
    <Message v-else-if="notFound" severity="warn" :closable="false">{{ t('wiki.share.notFound') }}</Message>
    <Message v-else-if="loadError" severity="error" :closable="false">{{ loadError }}</Message>
    <article v-else-if="page" class="page">
      <h1 dir="auto">{{ page.title }}</h1>
      <p class="muted expiry">{{ t('wiki.share.validUntil', { date: expires }) }}</p>
      <DocumentBody v-if="page.body" :doc="page.body" />
    </article>
  </main>
</template>

<style scoped>
.share {
  max-inline-size: 60rem;
  margin-inline: auto;
  padding: var(--raavi-space-4);
  display: grid;
  gap: var(--raavi-space-3);
}
.bar { margin-block-end: var(--raavi-space-2); }
.page { display: grid; gap: var(--raavi-space-3); }
h1 { margin: 0; font-size: 1.8rem; overflow-wrap: anywhere; }
.muted { color: var(--raavi-text-muted); font-size: 0.9rem; margin: 0; }
.expiry { margin-block-end: var(--raavi-space-2); }
</style>