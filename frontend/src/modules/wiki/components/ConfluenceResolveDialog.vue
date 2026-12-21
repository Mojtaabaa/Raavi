<script setup lang="ts">
import { ref } from 'vue'
import { useI18n } from 'vue-i18n'
import { useRouter } from 'vue-router'
import { useToast } from 'primevue/usetoast'
import Dialog from 'primevue/dialog'
import InputText from 'primevue/inputtext'
import Button from 'primevue/button'
import Message from 'primevue/message'
import { wikiApi, contentRoute } from '@/core/api/wiki'
import { errorMessage } from '@/core/api/errors'

const visible = defineModel<boolean>('visible', { required: true })

const { t, te } = useI18n()
const router = useRouter()
const toast = useToast()

const url = ref('')
const busy = ref(false)

async function resolve() {
  const pageUrl = url.value.trim()
  if (!pageUrl || busy.value) return
  busy.value = true
  try {
    const hit = await wikiApi.resolveConfluencePage({ pageUrl })
    visible.value = false
    url.value = ''
    await router.push(contentRoute({ id: hit.contentId, spaceKey: hit.spaceKey, slug: undefined }))
  } catch (e) {
    toast.add({ severity: 'error', summary: errorMessage(e, t, te), life: 6000 })
  } finally {
    busy.value = false
  }
}
</script>

<template>
  <Dialog
    v-model:visible="visible"
    modal
    :header="t('wiki.confluence.resolveTitle')"
    class="confluence-resolve"
    data-testid="confluence-resolve-dialog"
    @hide="url = ''"
  >
    <p class="muted">{{ t('wiki.confluence.resolveIntro') }}</p>
    <label for="cf-resolve-url">{{ t('wiki.confluence.resolveUrl') }}</label>
    <InputText id="cf-resolve-url" v-model="url" dir="ltr" class="wide" :placeholder="t('wiki.draft.confluenceImport.urlPlaceholder')" data-testid="confluence-resolve-url" @keyup.enter="resolve" />
    <Message severity="secondary" :closable="false">{{ t('wiki.confluence.resolveHint') }}</Message>
    <template #footer>
      <Button type="button" text :label="t('common.cancel')" @click="visible = false" />
      <Button type="button" icon="pi pi-search" :label="t('wiki.confluence.resolveGo')" :loading="busy" data-testid="confluence-resolve-submit" @click="resolve" />
    </template>
  </Dialog>
</template>

<style scoped>
.confluence-resolve .wide { inline-size: 100%; }
.confluence-resolve label { display: block; margin-block: var(--raavi-space-2) var(--raavi-space-1); font-size: 0.9rem; }
.muted { color: var(--raavi-text-muted); margin-block-end: var(--raavi-space-2); }
</style>