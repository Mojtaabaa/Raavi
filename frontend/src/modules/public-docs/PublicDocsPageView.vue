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
import { applyPublicPageHead } from './applyPublicPageHead'
import type { TextQuote } from '@/modules/editor/extensions/commentAnchors'
import type { HighlightColor } from '@/modules/editor/extensions/personalHighlights'
import { usePersonalHighlights } from '@/modules/wiki/composables/usePersonalHighlights'
import PersonalHighlightButtons from '@/modules/wiki/components/PersonalHighlightButtons.vue'
import PersonalHighlightsPanel from '@/modules/wiki/components/PersonalHighlightsPanel.vue'
import { useToast } from 'primevue/usetoast'
import { useConfirm } from 'primevue/useconfirm'

const route = useRoute()
const { t, te } = useI18n()
const toast = useToast()
const confirm = useConfirm()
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

const selection = ref<TextQuote | null>(null)
const selectionRect = ref<{ top: number; left: number } | null>(null)
const documentBodyRef = ref<InstanceType<typeof DocumentBody> | null>(null)
const highlightLocatedIds = ref<string[]>([])
const activePersonalHighlight = ref<string | null>(null)
const highlightsPanelOpen = ref(false)
const {
  items: personalHighlightItems,
  addFromQuote: addPersonalHighlightFromQuote,
  remove: removePersonalHighlight,
  clearAll: clearPersonalHighlights,
  removeOrphans: removePersonalHighlightOrphans,
} = usePersonalHighlights({
  contentId: computed(() => null),
  versionId: computed(() => page.value?.versionId ?? null),
  publicSpaceKey: spaceKey,
  publicSlug: slug,
  isPublicGuest: computed(() => !!page.value && !page.value.isPreview),
})

function onQuote(q: TextQuote | null) {
  selection.value = q
  if (q) {
    const sel = window.getSelection()
    if (sel && sel.rangeCount > 0) {
      const rect = sel.getRangeAt(0).getBoundingClientRect?.()
      selectionRect.value = rect
        ? { top: rect.bottom + window.scrollY + 8, left: Math.max(8, rect.left + window.scrollX) }
        : null
    }
  } else {
    selectionRect.value = null
  }
}

function applyPublicHighlight(color: HighlightColor) {
  if (!selection.value) return
  addPersonalHighlightFromQuote(selection.value, color)
  highlightsPanelOpen.value = true
  selection.value = null
  selectionRect.value = null
}

function jumpToPersonalHighlight(id: string) {
  activePersonalHighlight.value = id
  documentBodyRef.value?.scrollToPersonalHighlight(id)
}

function onPersonalHighlightClick(id: string) {
  confirm.require({
    message: t('wiki.highlights.removeClickConfirm'),
    accept: () => {
      removePersonalHighlight(id)
      if (activePersonalHighlight.value === id) activePersonalHighlight.value = null
      toast.add({ severity: 'info', summary: t('wiki.highlights.removed'), life: 2500 })
    },
  })
}

function confirmClearHighlights() {
  confirm.require({
    message: t('wiki.highlights.clearConfirm'),
    accept: () => {
      clearPersonalHighlights()
      activePersonalHighlight.value = null
    },
  })
}

function pruneHighlightOrphans() {
  const removed = removePersonalHighlightOrphans(highlightLocatedIds.value)
  if (removed > 0) {
    toast.add({ severity: 'info', summary: t('wiki.highlights.removed'), life: 2500 })
  }
}

async function load() {
  loading.value = true
  notFound.value = false
  loadError.value = ''
  try {
    page.value = await publicDocsApi.page(spaceKey.value, slug.value, previewToken.value)
    attachmentUrls.value = page.value.attachmentTokens ?? {}
    applyPublicPageHead(page.value, portal?.value ?? null, !!page.value.isPreview)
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
    <div class="public-docs__page-tools">
      <Button
        v-if="!page.isPreview"
        type="button"
        size="small"
        outlined
        icon="pi pi-palette"
        :aria-pressed="highlightsPanelOpen"
        :label="t('wiki.highlights.togglePanel')"
        data-testid="highlights-panel-toggle"
        @click="highlightsPanelOpen = !highlightsPanelOpen"
      />
      <Button
        v-if="showToc"
        class="public-docs__nav-toggle"
        type="button"
        size="small"
        outlined
        :label="tocOpen ? t('publicDocs.hideToc') : t('publicDocs.showToc')"
        @click="tocOpen = !tocOpen"
      />
    </div>
    <div class="public-docs-page__body" :class="{ 'public-docs-page__body--with-toc': showToc }">
      <article class="public-docs-page__article">
        <PersonalHighlightsPanel
          v-if="!page.isPreview && highlightsPanelOpen"
          :items="personalHighlightItems"
          :located-ids="highlightLocatedIds"
          :active-id="activePersonalHighlight"
          @select="jumpToPersonalHighlight"
          @remove="(id) => removePersonalHighlight(id)"
          @clear="confirmClearHighlights"
          @prune-orphans="pruneHighlightOrphans"
        />
        <DocumentBody
          ref="documentBodyRef"
          :doc="page.body"
          :anchors="[]"
          :personal-highlights="page.isPreview ? null : personalHighlightItems"
          :active-personal-highlight="activePersonalHighlight"
          @quote="onQuote"
          @highlight-click="onPersonalHighlightClick"
          @highlight-located="(ids) => (highlightLocatedIds = ids)"
        />
        <div
          v-if="selection && !page.isPreview"
          class="public-docs-highlight-bar"
          role="region"
          :aria-label="t('wiki.highlights.selection')"
          :style="selectionRect ? { position: 'absolute', top: selectionRect.top + 'px', left: selectionRect.left + 'px' } : {}"
        >
          <PersonalHighlightButtons @pick="applyPublicHighlight" />
        </div>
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
.public-docs__page-tools {
  display: flex;
  flex-wrap: wrap;
  gap: 0.5rem;
  margin-block-end: 0.75rem;
}
.public-docs-highlight-bar {
  position: sticky;
  inset-block-end: 1rem;
  z-index: 50;
  display: flex;
  gap: 0.5rem;
  padding: 0.5rem;
  background: var(--raavi-surface, #fff);
  border: 1px solid var(--raavi-border);
  border-radius: var(--raavi-radius-sm);
  box-shadow: 0 4px 16px rgb(0 0 0 / 0.12);
}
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
