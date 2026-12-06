<script setup lang="ts">
import { computed, onBeforeUnmount, onMounted, ref } from 'vue'
import { useI18n } from 'vue-i18n'
import { useRouter } from 'vue-router'
import { useToast } from 'primevue/usetoast'
import Button from 'primevue/button'
import InputText from 'primevue/inputtext'
import Select from 'primevue/select'
import Tag from 'primevue/tag'
import Message from 'primevue/message'
import { useAuthStore } from '@/stores/auth'
import { useHostStore } from '@/stores/host'
import { formatDate } from '@/core/i18n/locales'
import { useLocaleStore } from '@/stores/locale'
import { listCaptures, type QuickCapture } from './quickCaptureStorage'
import { removeCaptureRemote, syncCaptures } from './captureSync'
import { filterCaptures, type CaptureKindFilter } from './knowledgeQueueFilters'
import {
  startPageFromNote,
  startTaskFromCapture,
  startWebImport,
} from '@/modules/inbox/useCaptureInboxActions'

const { t } = useI18n()
const router = useRouter()
const toast = useToast()
const auth = useAuthStore()
const host = useHostStore()
const locale = useLocaleStore()

const items = ref<QuickCapture[]>([])
const syncBusy = ref(false)
const syncOffline = ref(false)
const kindFilter = ref<CaptureKindFilter>('all')
const query = ref('')

const kindOptions = computed(() => [
  { value: 'all' as const, label: t('knowledgeQueue.filterAll') },
  { value: 'note' as const, label: t('capture.kinds.note') },
  { value: 'link' as const, label: t('capture.kinds.link') },
  { value: 'web' as const, label: t('capture.kinds.web') },
  { value: 'task' as const, label: t('capture.kinds.task') },
])

const visibleItems = computed(() => filterCaptures(items.value, kindFilter.value, query.value))

function refresh() {
  items.value = listCaptures(host.tenant?.slug, auth.me?.id)
}

async function runSync() {
  syncBusy.value = true
  try {
    const r = await syncCaptures(host.tenant?.slug, auth.me?.id)
    items.value = r.items
    syncOffline.value = r.usedLocalFallback
    if (r.usedLocalFallback) {
      toast.add({ severity: 'warn', summary: t('knowledgeQueue.syncOffline'), life: 4500 })
    }
  } finally {
    syncBusy.value = false
  }
}

function openQuickCapture() {
  window.dispatchEvent(new CustomEvent('raavi:quick-capture'))
}

function openUrl(cap: QuickCapture) {
  if (cap.kind !== 'link' && cap.kind !== 'web') return
  try {
    const u = new URL(cap.body.trim())
    if (u.protocol === 'http:' || u.protocol === 'https:') {
      window.open(u.toString(), '_blank', 'noopener,noreferrer')
    }
  } catch {
    /* ignore */
  }
}

function importItem(cap: QuickCapture) {
  if (!startWebImport(router, cap, host.tenant?.slug, auth.me?.id)) {
    toast.add({ severity: 'warn', summary: t('knowledgeQueue.needSpace'), life: 4000 })
    return
  }
  refresh()
}

function createPage(cap: QuickCapture) {
  if (!startPageFromNote(router, cap, host.tenant?.slug, auth.me?.id)) {
    toast.add({ severity: 'warn', summary: t('knowledgeQueue.needSpace'), life: 4000 })
    return
  }
  refresh()
}

function createTask(cap: QuickCapture) {
  if (!startTaskFromCapture(router, cap, host.tenant?.slug, auth.me?.id)) {
    toast.add({ severity: 'warn', summary: t('knowledgeQueue.needSpace'), life: 4000 })
    return
  }
  refresh()
}

async function copyNote(cap: QuickCapture) {
  if (cap.kind !== 'note' || !cap.body.trim()) return
  try {
    await navigator.clipboard.writeText(cap.body)
    toast.add({ severity: 'success', summary: t('knowledgeQueue.copied'), life: 2500 })
  } catch {
    toast.add({ severity: 'error', summary: t('knowledgeQueue.copyFailed'), life: 4000 })
  }
}

function rowPreview(cap: QuickCapture): string | null {
  const text = cap.body.trim()
  if (!text) return null
  if (cap.kind === 'link' || cap.kind === 'web') return text
  return text.length > 160 ? `${text.slice(0, 160)}…` : text
}

function isUrlKind(cap: QuickCapture) {
  return cap.kind === 'link' || cap.kind === 'web'
}

async function deleteItem(cap: QuickCapture) {
  await removeCaptureRemote(host.tenant?.slug, auth.me?.id, cap.id)
  refresh()
}

function onCaptureSaved() {
  refresh()
}

onMounted(async () => {
  await runSync()
  window.addEventListener('raavi:capture-saved', onCaptureSaved)
})

onBeforeUnmount(() => {
  window.removeEventListener('raavi:capture-saved', onCaptureSaved)
})
</script>

<template>
  <section class="page" data-testid="knowledge-queue">
    <header class="head">
      <h1>{{ t('knowledgeQueue.title') }}</h1>
      <p class="muted">{{ t('knowledgeQueue.intro') }}</p>
    </header>
    <div class="toolbar">
      <Button
        icon="pi pi-bookmark"
        :label="t('capture.button')"
        data-testid="knowledge-queue-capture"
        @click="openQuickCapture"
      />
      <Button
        text
        icon="pi pi-refresh"
        :label="t('knowledgeQueue.refresh')"
        :loading="syncBusy"
        data-testid="knowledge-queue-refresh"
        @click="runSync"
      />
      <Button
        as="router-link"
        text
        icon="pi pi-inbox"
        :label="t('knowledgeQueue.allCaptures')"
        :to="{ name: 'inbox', query: { filter: 'captures' } }"
      />
    </div>
    <div v-if="items.length > 0" class="filters" role="search" :aria-label="t('knowledgeQueue.searchLabel')">
      <Select
        v-model="kindFilter"
        :options="kindOptions"
        option-label="label"
        option-value="value"
        :aria-label="t('knowledgeQueue.filterKind')"
        data-testid="knowledge-queue-kind-filter"
      />
      <InputText
        v-model="query"
        type="search"
        :placeholder="t('knowledgeQueue.searchPlaceholder')"
        :aria-label="t('knowledgeQueue.searchPlaceholder')"
        data-testid="knowledge-queue-search"
      />
    </div>
    <Message v-if="syncOffline" severity="warn" :closable="false" class="offline-msg">{{ t('knowledgeQueue.syncOfflineHint') }}</Message>
    <p v-if="items.length === 0" class="empty muted">{{ t('knowledgeQueue.empty') }}</p>
    <p v-else-if="visibleItems.length === 0" class="empty muted">{{ t('knowledgeQueue.noMatches') }}</p>
    <ul v-else class="list">
      <li v-for="cap in visibleItems" :key="cap.id" class="row">
        <div class="body">
          <div class="meta">
            <span class="title" dir="auto">{{ cap.title }}</span>
            <Tag :value="t(`capture.kinds.${cap.kind}`)" severity="secondary" />
          </div>
          <a
            v-if="isUrlKind(cap)"
            class="url"
            dir="ltr"
            :href="cap.body"
            rel="noopener noreferrer"
            target="_blank"
            >{{ cap.body }}</a
          >
          <p v-else-if="rowPreview(cap)" class="preview muted" dir="auto">{{ rowPreview(cap) }}</p>
          <time class="when muted" :datetime="cap.createdAt">{{
            formatDate(cap.createdAt, locale.locale, { dateStyle: 'medium', timeStyle: 'short' })
          }}</time>
        </div>
        <div class="actions" role="group" :aria-label="t('knowledgeQueue.rowActions')">
          <template v-if="cap.kind === 'web' || cap.kind === 'link'">
            <Button text size="small" icon="pi pi-download" :label="t('knowledgeQueue.import')" @click="importItem(cap)" />
            <Button text size="small" icon="pi pi-external-link" :label="t('knowledgeQueue.openUrl')" @click="openUrl(cap)" />
          </template>
          <template v-else-if="cap.kind === 'note'">
            <Button text size="small" icon="pi pi-file" :label="t('knowledgeQueue.createPage')" @click="createPage(cap)" />
            <Button text size="small" icon="pi pi-copy" :label="t('knowledgeQueue.copyNote')" @click="copyNote(cap)" />
          </template>
          <template v-else-if="cap.kind === 'task'">
            <Button text size="small" icon="pi pi-check-square" :label="t('knowledgeQueue.createTask')" @click="createTask(cap)" />
          </template>
          <Button
            text
            rounded
            size="small"
            severity="danger"
            icon="pi pi-trash"
            :aria-label="t('capture.delete')"
            @click="deleteItem(cap)"
          />
        </div>
      </li>
    </ul>
  </section>
</template>

<style scoped>
.head h1 {
  margin-block-end: 0.25rem;
}
.toolbar {
  display: flex;
  flex-wrap: wrap;
  gap: 0.5rem;
  margin-block: 1rem;
}
.filters {
  display: flex;
  flex-wrap: wrap;
  gap: 0.5rem;
  margin-block-end: 0.75rem;
  align-items: center;
}
.filters input {
  min-inline-size: 12rem;
  flex: 1 1 14rem;
}
.offline-msg {
  margin-block-end: 0.75rem;
}
.list {
  list-style: none;
  margin: 0;
  padding: 0;
}
.row {
  display: flex;
  flex-wrap: wrap;
  align-items: flex-start;
  justify-content: space-between;
  gap: 0.75rem;
  padding-block: 0.75rem;
  border-block-end: 1px solid var(--p-content-border-color);
}
.meta {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  gap: 0.5rem;
}
.title {
  font-weight: 600;
}
.url {
  display: block;
  font-size: 0.875rem;
  word-break: break-all;
  margin-block-start: 0.25rem;
}
.preview {
  margin: 0.25rem 0 0;
  font-size: 0.875rem;
  white-space: pre-wrap;
}
.when {
  display: block;
  font-size: 0.8125rem;
  margin-block-start: 0.35rem;
}
.actions {
  display: flex;
  flex-wrap: wrap;
  gap: 0.25rem;
  align-items: center;
}
.empty {
  margin-block-start: 2rem;
}
@media (max-width: 640px) {
  .toolbar {
    flex-direction: column;
    align-items: stretch;
  }
  .row {
    flex-direction: column;
    align-items: stretch;
  }
  .actions {
    inline-size: 100%;
    justify-content: flex-start;
  }
}
</style>