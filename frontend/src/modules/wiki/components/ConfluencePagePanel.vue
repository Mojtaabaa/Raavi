<script setup lang="ts">
import { computed, onMounted, ref, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import { useRouter } from 'vue-router'
import { useToast } from 'primevue/usetoast'
import Button from 'primevue/button'
import Tag from 'primevue/tag'
import Message from 'primevue/message'
import { ApiError } from '@/core/api/http'
import { wikiApi, type ConfluencePageLink } from '@/core/api/wiki'
import { errorMessage } from '@/core/api/errors'
import { useAuthStore } from '@/stores/auth'

const props = defineProps<{ contentId: string; canEdit: boolean }>()
const emit = defineEmits<{ synced: [] }>()

const { t, te } = useI18n()
const toast = useToast()
const router = useRouter()
const auth = useAuthStore()

const link = ref<ConfluencePageLink | null>(null)
const loading = ref(false)
const syncing = ref(false)

const needsAdminConnection = computed(
  () => props.canEdit && link.value && !link.value.hasWorkspaceToken,
)

const showVersions = computed(
  () =>
    link.value &&
    (link.value.latestImportedVersion != null ||
      link.value.remoteVersion != null ||
      link.value.remoteProbeFailed),
)

async function load() {
  loading.value = true
  try {
    link.value = await wikiApi.confluencePageLink(props.contentId, { probe: true })
  } catch (e) {
    if (e instanceof ApiError && e.status === 404) {
      link.value = null
    } else {
      toast.add({ severity: 'error', summary: errorMessage(e, t, te), life: 6000 })
    }
  } finally {
    loading.value = false
  }
}

async function sync() {
  if (!link.value?.canSync || syncing.value) return
  syncing.value = true
  try {
    const r = await wikiApi.confluencePageSync(props.contentId, {})
    if (r.changed) {
      toast.add({
        severity: 'success',
        summary: t('wiki.confluence.synced', { v: r.remoteVersion }),
        detail: r.warnings.length ? t('wiki.confluence.warnings', { n: r.warnings.length }) : undefined,
        life: 6000,
      })
      emit('synced')
    } else {
      toast.add({ severity: 'info', summary: t('wiki.confluence.unchanged'), life: 4000 })
    }
    await load()
  } catch (e) {
    toast.add({ severity: 'error', summary: errorMessage(e, t, te), life: 6000 })
  } finally {
    syncing.value = false
  }
}

function openMigrationSettings() {
  void router.push({ name: 'admin-migrations' })
}

function openConfluence() {
  const url = link.value?.confluenceUrl
  if (url) window.open(url, '_blank', 'noopener,noreferrer')
}

async function copyConfluenceUrl() {
  const url = link.value?.confluenceUrl
  if (!url) return
  try {
    await navigator.clipboard.writeText(url)
    toast.add({ severity: 'success', summary: t('wiki.confluence.copied'), life: 2500 })
  } catch {
    toast.add({ severity: 'warn', summary: t('wiki.confluence.copyFailed'), life: 4000 })
  }
}

onMounted(() => void load())
watch(() => props.contentId, () => void load())
</script>

<template>
  <section v-if="link" class="confluence-panel" data-testid="confluence-page-panel" :aria-label="t('wiki.confluence.title')">
    <header>
      <h2>{{ t('wiki.confluence.title') }}</h2>
      <div class="actions">
        <Button
          v-if="link.confluenceUrl"
          type="button"
          size="small"
          icon="pi pi-external-link"
          :label="t('wiki.confluence.open')"
          :disabled="loading"
          data-testid="confluence-external-link"
          @click="openConfluence"
        />
        <Button
          v-if="link.confluenceUrl"
          type="button"
          size="small"
          text
          icon="pi pi-copy"
          :aria-label="t('wiki.confluence.copyLink')"
          :disabled="loading"
          data-testid="confluence-copy-link"
          @click="copyConfluenceUrl"
        />
        <Button
          v-if="link.canSync"
          type="button"
          size="small"
          icon="pi pi-refresh"
          :label="t('wiki.confluence.sync')"
          :loading="syncing"
          :disabled="loading"
          data-testid="confluence-sync"
          @click="sync"
        />
      </div>
    </header>
    <p v-if="loading" class="muted small">{{ t('wiki.confluence.loading') }}</p>
    <template v-else>
      <p class="muted small">{{ t('wiki.confluence.intro') }}</p>
      <p class="muted small">{{ t('wiki.confluence.attachmentsNote') }}</p>
      <p v-if="link.sourceContentId" class="meta muted small" dir="ltr">
        pageId={{ link.sourceContentId }}
      </p>
      <p v-if="showVersions" class="versions muted small">
        <span v-if="link.latestImportedVersion != null">{{ t('wiki.confluence.importedVersion', { v: link.latestImportedVersion }) }}</span>
        <span v-if="link.remoteVersion != null">
          <template v-if="link.latestImportedVersion != null"> · </template>
          {{ t('wiki.confluence.remoteVersion', { v: link.remoteVersion }) }}
        </span>
        <span v-else-if="link.remoteProbeFailed">{{ t('wiki.confluence.remoteProbeFailed') }}</span>
      </p>
      <Tag v-if="link.hasRemoteUpdate" severity="warn" icon="pi pi-exclamation-circle" :value="t('wiki.confluence.updateAvailable')" data-testid="confluence-update-tag" />
      <Tag v-else-if="link.remoteVersion != null && link.latestImportedVersion != null && link.remoteVersion === link.latestImportedVersion" severity="success" icon="pi pi-check" :value="t('wiki.confluence.upToDate')" />
    </template>
    <Message v-if="needsAdminConnection" severity="info" :closable="false" data-testid="confluence-needs-connection">
      {{ auth.me?.isTenantAdministrator ? t('wiki.confluence.adminConfigureSelf') : t('wiki.confluence.adminConfigureAsk') }}
      <Button
        v-if="auth.me?.isTenantAdministrator"
        type="button"
        text
        size="small"
        :label="t('wiki.confluence.openMigration')"
        data-testid="confluence-open-migration"
        @click="openMigrationSettings"
      />
    </Message>
  </section>
</template>

<style scoped>
.confluence-panel {
  display: grid;
  gap: var(--raavi-space-2);
  border-block-start: 1px solid var(--raavi-border);
  padding-block-start: var(--raavi-space-3);
}
header { display: flex; flex-wrap: wrap; justify-content: space-between; gap: var(--raavi-space-2); align-items: center; }
h2 { margin: 0; font-size: 1rem; }
.actions { display: flex; flex-wrap: wrap; gap: var(--raavi-space-2); align-items: center; }
.muted { color: var(--raavi-text-muted); }
.small { font-size: 0.9rem; }
.meta { margin: 0; }
.versions { margin: 0; }
</style>