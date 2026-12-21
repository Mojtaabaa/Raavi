<script setup lang="ts">
import { computed, onMounted, ref } from 'vue'
import { useI18n } from 'vue-i18n'
import { useToast } from 'primevue/usetoast'
import Button from 'primevue/button'
import InputText from 'primevue/inputtext'
import Textarea from 'primevue/textarea'
import ToggleSwitch from 'primevue/toggleswitch'
import Message from 'primevue/message'
import DataTable from 'primevue/datatable'
import Column from 'primevue/column'
import { wikiApi, type PublicPageMatrixItem, type PublicPortalAdmin } from '@/core/api/wiki'
import { errorMessage } from '@/core/api/errors'
import { prefixed } from '@/core/runtime/base'
import { useSpaceContext } from '../spaceContext'
import { publicPageUrl } from '@/modules/public-docs/publicPageUrl'

const { t, te } = useI18n()
const toast = useToast()
const ctx = useSpaceContext()

const portal = ref<PublicPortalAdmin | null>(null)
const pages = ref<PublicPageMatrixItem[]>([])
const busy = ref(false)

const spaceKey = computed(() => ctx.space.value!.key)
const docsBase = computed(() => prefixed(`/docs/${encodeURIComponent(spaceKey.value)}`))

const fail = (e: unknown) => toast.add({ severity: 'error', summary: errorMessage(e, t, te), life: 6000 })
const ok = () => toast.add({ severity: 'success', summary: t('common.saved'), life: 2500 })

async function load() {
  busy.value = true
  try {
    portal.value = await wikiApi.publicPortalAdmin(spaceKey.value)
    pages.value = await wikiApi.publicPagesMatrix(spaceKey.value)
  } catch (e) {
    fail(e)
  } finally {
    busy.value = false
  }
}

onMounted(() => void load())

async function savePortal() {
  if (!portal.value) return
  busy.value = true
  try {
    const p = portal.value
    portal.value = await wikiApi.updatePublicPortal(spaceKey.value, {
      enabled: p.enabled,
      portalTitle: p.portalTitle,
      portalDescription: p.portalDescription,
      defaultLocale: p.defaultLocale,
      homePageContentId: p.homePageContentId,
      showSearch: p.showSearch,
      showToc: p.showToc,
      showBreadcrumbs: p.showBreadcrumbs,
      showLastUpdated: p.showLastUpdated,
      showContributors: p.showContributors,
      footerMarkdown: p.footerMarkdown,
      seoSiteName: p.seoSiteName,
      defaultOgImageUrl: p.defaultOgImageUrl,
    })
    ok()
  } catch (e) {
    fail(e)
  } finally {
    busy.value = false
  }
}

async function togglePage(row: PublicPageMatrixItem, isPublic: boolean) {
  busy.value = true
  try {
    const updated = await wikiApi.updatePagePublicSettings(row.contentId, {
      isPublic,
      allowSearchIndexing: row.allowSearchIndexing,
      metaDescription: row.metaDescription,
      seoTitle: row.seoTitle ?? null,
      robotsNoArchive: row.robotsNoArchive ?? false,
    })
    const idx = pages.value.findIndex((p) => p.contentId === row.contentId)
    if (idx >= 0) pages.value[idx] = updated
    ok()
    if (isPublic) portal.value = await wikiApi.publicPortalAdmin(spaceKey.value)
  } catch (e) {
    fail(e)
    await load()
  } finally {
    busy.value = false
  }
}

const bulkBusy = ref(false)

async function bulkPublish() {
  bulkBusy.value = true
  try {
    const result = await wikiApi.bulkPublishSpacePages(spaceKey.value)
    toast.add({ severity: 'success', summary: t('publicDocs.admin.bulkPublished', { count: result.published, skipped: result.skipped }), life: 4000 })
    await load()
  } catch (e) {
    fail(e)
  } finally {
    bulkBusy.value = false
  }
}

async function copyUrl(slug: string) {
  const url = publicPageUrl(spaceKey.value, slug)
  await navigator.clipboard.writeText(url)
  toast.add({ severity: 'info', summary: t('publicDocs.admin.copied'), life: 2000 })
}

async function preview(row: PublicPageMatrixItem) {
  try {
    const token = await wikiApi.createPublicPreviewToken(spaceKey.value, row.contentId)
    const url = `${window.location.origin}${docsBase.value}/${encodeURIComponent(row.slug)}?previewToken=${encodeURIComponent(token.token)}`
    window.open(url, '_blank', 'noopener,noreferrer')
  } catch (e) {
    fail(e)
  }
}
</script>

<template>
  <div v-if="portal" class="public-docs-admin">
    <Message v-if="!portal.tenantFeatureEnabled" severity="warn" :closable="false">{{ t('publicDocs.admin.tenantOff') }}</Message>
    <Message v-else-if="!portal.enabled && pages.some((p) => p.isPublic)" severity="warn" :closable="false">{{ t('publicDocs.admin.portalOffWithPublicPages') }}</Message>
    <p class="muted">{{ t('publicDocs.admin.intro') }}</p>
    <form class="form" @submit.prevent="savePortal">
      <div class="row-toggle">
        <label for="pd-enabled">{{ t('publicDocs.admin.portalEnabled') }}</label>
        <ToggleSwitch v-model="portal.enabled" input-id="pd-enabled" />
      </div>
      <label for="pd-title">{{ t('publicDocs.admin.portalTitle') }}</label>
      <InputText id="pd-title" v-model="portal.portalTitle" maxlength="200" />
      <label for="pd-desc">{{ t('publicDocs.admin.portalDescription') }}</label>
      <Textarea id="pd-desc" v-model="portal.portalDescription" rows="2" maxlength="1000" auto-resize />
      <label for="pd-site-name">{{ t('publicDocs.admin.seoSiteName') }}</label>
      <InputText id="pd-site-name" v-model="portal.seoSiteName" maxlength="200" />
      <label for="pd-og">{{ t('publicDocs.admin.defaultOgImageUrl') }}</label>
      <InputText id="pd-og" v-model="portal.defaultOgImageUrl" maxlength="500" dir="ltr" />
      <div class="row-toggle">
        <label for="pd-search">{{ t('publicDocs.admin.showSearch') }}</label>
        <ToggleSwitch v-model="portal.showSearch" input-id="pd-search" />
      </div>
      <div class="row-toggle">
        <label for="pd-toc">{{ t('publicDocs.admin.showToc') }}</label>
        <ToggleSwitch v-model="portal.showToc" input-id="pd-toc" />
      </div>
      <Button type="submit" :label="t('common.save')" :loading="busy" />
    </form>

    <div class="pages-header">
      <h2>{{ t('publicDocs.admin.pagesTitle') }}</h2>
      <Button size="small" outlined icon="pi pi-eye" :label="t('publicDocs.admin.bulkPublish')" :loading="bulkBusy" @click="bulkPublish" />
    </div>
    <DataTable :value="pages" size="small" striped-rows data-testid="public-pages-matrix">
      <Column field="title" :header="t('wiki.page.title')" />
      <Column :header="t('publicDocs.admin.public')">
        <template #body="{ data }">
          <ToggleSwitch
            :model-value="data.isPublic"
            :disabled="!data.wikiPublished || data.viewRestrictionsBlockPublic"
            :aria-label="t('publicDocs.admin.public')"
            @update:model-value="(v: boolean) => togglePage(data, v)"
          />
        </template>
      </Column>
      <Column :header="t('publicDocs.admin.indexing')">
        <template #body="{ data }">
          <ToggleSwitch
            v-model="data.allowSearchIndexing"
            :disabled="!data.isPublic"
            @update:model-value="() => void togglePage(data, true)"
          />
        </template>
      </Column>
      <Column :header="t('common.actions')">
        <template #body="{ data }">
          <Button v-if="data.isPublic" text size="small" :label="t('publicDocs.admin.copyUrl')" @click="copyUrl(data.slug)" />
          <Button text size="small" :label="t('publicDocs.admin.preview')" @click="preview(data)" />
        </template>
      </Column>
    </DataTable>
    <p v-if="pages.some((p) => p.viewRestrictionsBlockPublic)" class="muted">{{ t('publicDocs.admin.restrictionsHint') }}</p>
  </div>
  <p v-else class="muted">{{ t('common.loading') }}</p>
</template>

<style scoped>
.public-docs-admin { display: grid; gap: var(--raavi-space-3); }
.form { display: grid; gap: var(--raavi-space-2); max-inline-size: 36rem; }
.row-toggle { display: flex; align-items: center; justify-content: space-between; gap: var(--raavi-space-2); }
.muted { color: var(--raavi-text-muted); }
.pages-header { display: flex; align-items: center; gap: var(--raavi-space-3); flex-wrap: wrap; margin-block-start: var(--raavi-space-4); }
.pages-header h2 { margin: 0; font-size: 1.1rem; flex: 1; }
h2 { margin: var(--raavi-space-4) 0 0; font-size: 1.1rem; }
</style>
