<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import { useToast } from 'primevue/usetoast'
import { useConfirm } from 'primevue/useconfirm'
import Dialog from 'primevue/dialog'
import Button from 'primevue/button'
import Checkbox from 'primevue/checkbox'
import Message from 'primevue/message'
import Tag from 'primevue/tag'
import ToggleSwitch from 'primevue/toggleswitch'
import CalendarDateInput from '@/app/CalendarDateInput.vue'
import { wikiApi, type PagePublicAccess, type ShareLink } from '@/core/api/wiki'
import { errorMessage } from '@/core/api/errors'
import { formatDate } from '@/core/i18n/locales'
import { useLocaleStore } from '@/stores/locale'
import { publicPageUrl } from '@/modules/public-docs/publicPageUrl'

const props = defineProps<{ contentId: string; visible: boolean }>()
const emit = defineEmits<{ 'update:visible': [v: boolean] }>()
const { t, te } = useI18n()
const toast = useToast()
const confirm = useConfirm()
const locale = useLocaleStore()

const access = ref<PagePublicAccess | null>(null)
const links = ref<ShareLink[]>([])
const loading = ref(false)
const saving = ref(false)
const showTokenLinks = ref(false)
const creating = ref(false)
const allowComment = ref(false)
const expiresAt = ref('')
const newToken = ref<string | null>(null)
const newUrl = ref('')

function defaultExpiry(): string {
  const d = new Date()
  d.setUTCDate(d.getUTCDate() + 7)
  return `${d.toISOString().slice(0, 10)}T23:59`
}

const publicUrl = computed(() =>
  access.value ? publicPageUrl(access.value.spaceKey, access.value.slug) : '',
)

watch(
  () => props.visible,
  async (open) => {
    if (!open) {
      newToken.value = null
      newUrl.value = ''
      showTokenLinks.value = false
      return
    }
    expiresAt.value = defaultExpiry()
    allowComment.value = false
    await refresh()
  },
  { immediate: true },
)

async function refresh() {
  loading.value = true
  try {
    access.value = await wikiApi.pagePublicAccess(props.contentId)
    if (access.value.canManage) {
      links.value = await wikiApi.shareLinks(props.contentId)
    } else {
      links.value = []
    }
  } catch (e) {
    toast.add({ severity: 'error', summary: errorMessage(e, t, te), life: 5000 })
  } finally {
    loading.value = false
  }
}

async function onPublicToggle(value: boolean) {
  if (!access.value?.canManage) return
  if (value && !access.value.wikiPublished) {
    toast.add({ severity: 'warn', summary: t('wiki.share.publishFirst'), life: 5000 })
    return
  }
  saving.value = true
  try {
    await wikiApi.updatePagePublicSettings(props.contentId, {
      isPublic: value,
      allowSearchIndexing: access.value.allowSearchIndexing,
      metaDescription: access.value.metaDescription,
      seoTitle: access.value.seoTitle,
      canonicalUrl: access.value.canonicalUrl,
      ogImageUrl: access.value.ogImageUrl,
      robotsNoArchive: access.value.robotsNoArchive,
    })
    access.value = await wikiApi.pagePublicAccess(props.contentId)
    toast.add({ severity: 'success', summary: value ? t('wiki.share.publicOn') : t('wiki.share.publicOff'), life: 3000 })
  } catch (e) {
    toast.add({ severity: 'error', summary: errorMessage(e, t, te), life: 6000 })
    await refresh()
  } finally {
    saving.value = false
  }
}

function shareUrl(token: string) {
  return `${window.location.origin}/share/${encodeURIComponent(token)}`
}

async function create() {
  if (!expiresAt.value) return
  creating.value = true
  try {
    const iso = expiresAt.value.length <= 10 ? `${expiresAt.value}T23:59:59Z` : new Date(expiresAt.value).toISOString()
    const res = await wikiApi.createShareLink(props.contentId, { expiresAt: iso, allowComment: allowComment.value })
    newToken.value = res.token
    newUrl.value = shareUrl(res.token)
    await refresh()
    await copyUrl(newUrl.value, true)
  } catch (e) {
    toast.add({ severity: 'error', summary: errorMessage(e, t, te), life: 6000 })
  } finally {
    creating.value = false
  }
}

async function copyUrl(url: string, quiet = false) {
  try {
    if (!navigator.clipboard?.writeText) throw new Error('unsupported')
    await navigator.clipboard.writeText(url)
    if (!quiet) toast.add({ severity: 'success', summary: t('wiki.share.copied'), life: 2500 })
  } catch {
    toast.add({ severity: 'warn', summary: t('handoff.errors.clipboard.failed'), life: 5000 })
  }
}

function revoke(link: ShareLink) {
  confirm.require({
    message: t('wiki.share.confirmRevoke'),
    header: t('common.confirmTitle'),
    icon: 'pi pi-exclamation-triangle',
    accept: async () => {
      try {
        await wikiApi.revokeShareLink(props.contentId, link.id)
        await refresh()
        toast.add({ severity: 'success', summary: t('wiki.share.revoked'), life: 2500 })
      } catch (e) {
        toast.add({ severity: 'error', summary: errorMessage(e, t, te), life: 6000 })
      }
    },
  })
}

function expiresLabel(at: string) {
  return formatDate(at, locale.locale, { dateStyle: 'medium', timeStyle: 'short' })
}

const sortedLinks = computed(() => [...links.value].sort((a, b) => b.createdAt.localeCompare(a.createdAt)))
</script>

<template>
  <Dialog
    :visible="visible"
    modal
    :header="t('wiki.share.title')"
    :style="{ inlineSize: 'min(40rem, 95vw)' }"
    @update:visible="(v) => emit('update:visible', v)"
  >
    <p class="muted">{{ t('wiki.share.helpSimple') }}</p>

    <section v-if="access" class="block">
      <div class="public-row">
        <label class="public-toggle" for="page-public-toggle">
          <ToggleSwitch
            v-if="access.canManage"
            input-id="page-public-toggle"
            :model-value="access.isPublic"
            :disabled="saving || loading"
            @update:model-value="onPublicToggle"
          />
          <span>{{ t('wiki.share.publicToggle') }}</span>
        </label>
      </div>
      <Message v-if="access.isPublic" severity="success" :closable="false">
        <div class="url-row">
          <code dir="ltr">{{ publicUrl }}</code>
          <Button size="small" icon="pi pi-copy" :label="t('wiki.share.copy')" @click="copyUrl(publicUrl)" />
          <Button
            as="a"
            size="small"
            icon="pi pi-external-link"
            :label="t('wiki.share.open')"
            :href="publicUrl"
            target="_blank"
            rel="noopener noreferrer"
          />
        </div>
      </Message>
      <p v-else-if="!access.wikiPublished" class="muted">{{ t('wiki.share.publishFirst') }}</p>
    </section>

    <section v-if="access?.canManage" class="block">
      <Button text :label="showTokenLinks ? t('wiki.share.hideTokenLinks') : t('wiki.share.showTokenLinks')" @click="showTokenLinks = !showTokenLinks" />
      <template v-if="showTokenLinks">
        <p class="muted">{{ t('wiki.share.tokenHelp') }}</p>
        <Message v-if="newToken" severity="success" :closable="false" data-testid="new-share-token">
          {{ t('wiki.share.createdOnce') }}
          <div class="token-row">
            <code dir="ltr">{{ newUrl }}</code>
            <Button size="small" icon="pi pi-copy" :label="t('wiki.share.copy')" @click="copyUrl(newUrl)" />
          </div>
        </Message>
        <div class="form">
          <CalendarDateInput id="share-expires" v-model="expiresAt" time :label="t('wiki.share.expires')" required data-testid="share-expires" />
          <label class="check" for="share-allow-comment">
            <Checkbox v-model="allowComment" binary input-id="share-allow-comment" />
            <span>{{ t('wiki.share.allowComment') }}</span>
          </label>
          <Button icon="pi pi-link" :label="t('wiki.share.generate')" :loading="creating" data-testid="create-share-link" @click="create" />
        </div>
        <p v-if="!loading && sortedLinks.length === 0" class="muted">{{ t('wiki.share.none') }}</p>
        <ul v-else class="list">
          <li v-for="link in sortedLinks" :key="link.id">
            <span :class="{ muted: !link.active }">{{ expiresLabel(link.expiresAt) }}</span>
            <Tag v-if="link.allowComment" severity="secondary">{{ t('wiki.share.commentsOn') }}</Tag>
            <Tag v-if="!link.active" severity="danger">{{ t('wiki.share.inactive') }}</Tag>
            <Button
              v-if="link.active"
              text
              size="small"
              severity="danger"
              icon="pi pi-times"
              :label="t('wiki.share.revoke')"
              :aria-label="t('wiki.share.revoke')"
              @click="revoke(link)"
            />
          </li>
        </ul>
      </template>
    </section>

    <template #footer>
      <Button :label="t('common.close')" @click="emit('update:visible', false)" />
    </template>
  </Dialog>
</template>

<style scoped>
.muted { color: var(--raavi-text-muted); font-size: 0.9rem; margin: 0 0 var(--raavi-space-2); }
.block h3 { margin: 0 0 var(--raavi-space-2); font-size: 1rem; }
.block + .block { margin-block-start: var(--raavi-space-4); }
.public-row { display: flex; align-items: center; gap: var(--raavi-space-2); margin-block-end: var(--raavi-space-2); }
.public-toggle { display: flex; align-items: center; gap: var(--raavi-space-2); }
.url-row, .token-row { display: flex; flex-wrap: wrap; gap: var(--raavi-space-2); align-items: center; margin-block-start: var(--raavi-space-2); }
.form { display: grid; gap: var(--raavi-space-3); max-inline-size: 24rem; margin-block-start: var(--raavi-space-2); }
.check { display: flex; align-items: center; gap: var(--raavi-space-2); }
.list { list-style: none; padding: 0; margin: var(--raavi-space-2) 0 0; display: grid; gap: var(--raavi-space-2); }
.list li { display: flex; flex-wrap: wrap; align-items: center; gap: var(--raavi-space-2); }
code { font-size: 0.85rem; overflow-wrap: anywhere; }
</style>