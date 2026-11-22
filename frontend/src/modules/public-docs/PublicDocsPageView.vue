<script setup lang="ts">
import { computed, inject, onMounted, provide, ref, shallowRef, watch, type Ref } from 'vue'
import { useI18n } from 'vue-i18n'
import { useRoute } from 'vue-router'
import Button from 'primevue/button'
import Message from 'primevue/message'
import { ApiError } from '@/core/api/http'
import { formatDate } from '@/core/i18n/locales'
import { publicDocsApi, type PublicPage, type PublicPortalConfig } from '@/core/api/publicDocs'
import { errorMessage } from '@/core/api/errors'
import { useLocaleStore } from '@/stores/locale'
import DocumentBody from '@/modules/wiki/components/DocumentBody.vue'
import PublicDocsToc from './PublicDocsToc.vue'
import { extractHeadings } from './extractHeadings'
import { publicAttachmentUrlsKey } from './publicAttachmentUrls'

const route = useRoute()
const { t, te } = useI18n()
const localeStore = useLocaleStore()
const portal = inject<Ref<PublicPortalConfig | null>>('publicDocsPortal')

const page = ref<PublicPage | null>(null)
const attachmentUrls = shallowRef<Record<string, string>>({})
provide(publicAttachmentUrlsKey, attachmentUrls)
const notFound = ref(false)
const loadError = ref('')
const loading = ref(true)
const tocOpen = ref(false)

const spaceKey = computed(() => route.params.spaceKey as string)
const slug = computed(() => route.params.slug as string)
const previewToken = computed(() => (typeof route.query.previewToken === 'string' ? route.query.previewToken : undefined))

const headings = computed(() => extractHeadings(page.value?.body ?? null))
const showToc = computed(() => portal?.value?.showToc && headings.value.length > 0)
const showBreadcrumbs = computed(() => portal?.value?.showBreadcrumbs !== false)
const showUpdated = computed(() => portal?.value?.showLastUpdated && page.value?.updatedAt)

async function load() {
  loading.value = true
  notFound.value = false
  loadError.value = ''
  try {
    page.value = await publicDocsApi.page(spaceKey.value, slug.value, previewToken.value)
    attachmentUrls.value = page.value.attachmentTokens ?? {}
    const siteTitle = portal?.value?.title ?? t('publicDocs.title')
    document.title = `${page.value.title} · ${siteTitle}`
    const desc = page.value.meta.description?.trim()
    let metaDesc = document.querySelector('meta[name="description"]')
    if (!metaDesc) {
      metaDesc = document.createElement('meta')
      metaDesc.setAttribute('name', 'description')
      document.head.appendChild(metaDesc)
    }
    metaDesc.setAttribute('content', desc ?? page.value.title)
    let robots = document.querySelector('meta[name="robots"]')
    if (!robots) {
      robots = document.createElement('meta')
      robots.setAttribute('name', 'robots')
      document.head.appendChild(robots)
    }
  const indexable = page.value.meta.allowSearchIndexing && !page.value.isPreview
  robots.setAttribute('content', indexable ? 'index,follow' : 'noindex,nofollow')
  } catch (e) {
    page.value = null
    notFound.value = e instanceof ApiError && e.status === 404
  if (notFound.value) {
    document.title = t('publicDocs.notFound')
  } else {
    loadError.value = errorMessage(e, t, te)
    document.title = t('publicDocs.title')
  }
  } finally {
    loading.value = false
  }
}

watch([spaceKey, slug, previewToken], () => void load(), { immediate: true })
onMounted(() => void load())
</script>

<template>
  <p v-if="loading" class="public-docs__page-loading">{{ t('common.loading') }}</p>
  <Message v-else-if="loadError" severity="error" :closable="false">{{ loadError }}</Message>
  <div v-else-if="notFound">
    <h1>{{ t('publicDocs.notFound') }}</h1>
    <p>{{ t('publicDocs.pageNotFoundHint') }}</p>
  </div>
  <div v-else-if="page" class="public-docs-page">
    <Message v-if="page.isPreview" severity="info" :closable="false">{{ t('publicDocs.previewBanner') }}</Message>
    <ul v-if="showBreadcrumbs && page.breadcrumbs.length" class="public-docs__breadcrumbs">
      <li v-for="(c, i) in page.breadcrumbs" :key="c.slug">
        <RouterLink :to="{ name: 'public-docs-page', params: { spaceKey, slug: c.slug } }">{{ c.title }}</RouterLink>
        <span v-if="i < page.breadcrumbs.length - 1" aria-hidden="true">/</span>
      </li>
      <li aria-current="page">{{ page.title }}</li>
    </ul>
    <h1 class="public-docs__page-title">{{ page.title }}</h1>
    <p v-if="showUpdated" class="public-docs__meta">
      {{ t('publicDocs.updated', { date: formatDate(page.updatedAt!, localeStore.locale) }) }}
    </p>
    <Button
      v-if="showToc"
      class="public-docs__nav-toggle"
      type="button"
      size="small"
      outlined
      :label="tocOpen ? t('publicDocs.hideToc') : t('publicDocs.showToc')"
      @click="tocOpen = !tocOpen"
    />
    <div class="public-docs-page__body" :class="{ 'public-docs-page__body--with-toc': showToc }">
      <article class="public-docs-page__article">
        <DocumentBody :doc="page.body" />
      </article>
      <aside
        v-if="showToc"
        class="public-docs__toc"
        :class="{ 'public-docs__toc--open': tocOpen }"
      >
        <PublicDocsToc :headings="headings" />
      </aside>
    </div>
  </div>
</template>

<style scoped>
.public-docs-page__body {
  display: block;
}
.public-docs-page__body--with-toc {
  display: grid;
  grid-template-columns: minmax(0, 1fr) min(14rem, 28vw);
  gap: 1.5rem;
}
@media (max-width: 768px) {
  .public-docs-page__body--with-toc {
    grid-template-columns: 1fr;
  }
  .public-docs__toc:not(.public-docs__toc--open) {
    display: none;
  }
}
</style>
