<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import { useToast } from 'primevue/usetoast'
import Dialog from 'primevue/dialog'
import Button from 'primevue/button'
import InputText from 'primevue/inputtext'
import Textarea from 'primevue/textarea'
import Checkbox from 'primevue/checkbox'
import Message from 'primevue/message'
import { wikiApi, type PageSeo, type UpdatePageSeoRequest } from '@/core/api/wiki'
import { errorMessage } from '@/core/api/errors'
import { prefixed } from '@/core/runtime/base'

const props = defineProps<{ contentId: string; visible: boolean }>()
const emit = defineEmits<{ 'update:visible': [v: boolean] }>()
const { t, te } = useI18n()
const toast = useToast()

const seo = ref<PageSeo | null>(null)
const form = ref<UpdatePageSeoRequest>({
  seoTitle: null,
  metaDescription: null,
  canonicalUrl: null,
  ogImageUrl: null,
  robotsNoArchive: false,
})
const loading = ref(false)
const saving = ref(false)

const displayTitle = computed(() => form.value.seoTitle?.trim() || t('wiki.seo.previewTitlePlaceholder'))
const displayDesc = computed(() => form.value.metaDescription?.trim() || seo.value?.suggestedMetaDescription || t('wiki.seo.previewDescPlaceholder'))

watch(
  () => props.visible,
  async (open) => {
    if (!open) return
    loading.value = true
    try {
      seo.value = await wikiApi.pageSeo(props.contentId)
      form.value = {
        seoTitle: seo.value.seoTitle,
        metaDescription: seo.value.metaDescription,
        canonicalUrl: seo.value.canonicalUrl,
        ogImageUrl: seo.value.ogImageUrl,
        robotsNoArchive: seo.value.robotsNoArchive,
      }
    } catch (e) {
      toast.add({ severity: 'error', summary: errorMessage(e, t, te), life: 6000 })
      emit('update:visible', false)
    } finally {
      loading.value = false
    }
  },
  { immediate: true },
)

function useSuggested() {
  if (seo.value?.suggestedMetaDescription) {
    form.value.metaDescription = seo.value.suggestedMetaDescription
  }
}

const defaultCanonical = () =>
  seo.value ? `${window.location.origin}${prefixed(seo.value.defaultCanonicalPath)}` : ''

const titleLength = computed(() =>
  form.value.seoTitle?.trim() ? form.value.seoTitle.trim().length : (seo.value?.titleLength ?? 0),
)
const descLength = computed(() => form.value.metaDescription?.trim().length ?? seo.value?.descriptionLength ?? 0)

async function save() {
  if (!seo.value?.canEdit) return
  saving.value = true
  try {
    seo.value = await wikiApi.updatePageSeo(props.contentId, form.value)
    toast.add({ severity: 'success', summary: t('wiki.seo.saved'), life: 3000 })
    emit('update:visible', false)
  } catch (e) {
    toast.add({ severity: 'error', summary: errorMessage(e, t, te), life: 6000 })
  } finally {
    saving.value = false
  }
}
</script>

<template>
  <Dialog
    :visible="visible"
    modal
    :header="t('wiki.seo.title')"
    :style="{ inlineSize: 'min(40rem, 95vw)' }"
    @update:visible="(v) => emit('update:visible', v)"
  >
    <p v-if="loading" class="muted">{{ t('common.loading') }}</p>
    <template v-else-if="seo">
      <Message v-if="!seo.isPublic" severity="info" :closable="false">{{ t('wiki.seo.memberNoIndex') }}</Message>
      <Message v-if="seo.imagesMissingAlt > 0" severity="warn" :closable="false">
        {{ t('wiki.seo.imagesMissingAlt', { count: seo.imagesMissingAlt }) }}
      </Message>

      <aside class="preview" aria-label="preview">
        <p class="preview__label">{{ t('wiki.seo.preview') }}</p>
        <div class="preview__serp">
          <p class="preview__serp-title" dir="auto">{{ displayTitle }}</p>
          <p class="preview__serp-url" dir="ltr">{{ defaultCanonical() }}</p>
          <p class="preview__serp-desc" dir="auto">{{ displayDesc }}</p>
        </div>
        <div class="preview__social">
          <p class="preview__card-title" dir="auto">{{ displayTitle }}</p>
          <p class="preview__card-desc" dir="auto">{{ displayDesc }}</p>
        </div>
      </aside>

      <Button v-if="seo.suggestedMetaDescription" text size="small" :label="t('wiki.seo.suggest')" @click="useSuggested" />
      <div class="form">
        <label for="seo-title">{{ t('wiki.seo.seoTitle') }}</label>
        <InputText id="seo-title" v-model="form.seoTitle" :disabled="!seo.canEdit" class="w-full" />
        <p class="muted" :class="{ warn: titleLength > 60 }">
          {{ t('wiki.seo.titleLength', { count: titleLength, max: 60 }) }}
        </p>

        <label for="seo-desc">{{ t('wiki.seo.metaDescription') }}</label>
        <Textarea id="seo-desc" v-model="form.metaDescription" rows="3" :disabled="!seo.canEdit" class="w-full" auto-resize />
        <p class="muted" :class="{ warn: descLength > 160 || (descLength > 0 && descLength < 50) }">
          {{ t('wiki.seo.descLength', { count: descLength, max: 160 }) }}
        </p>

        <label for="seo-canonical">{{ t('wiki.seo.canonical') }}</label>
        <InputText id="seo-canonical" v-model="form.canonicalUrl" :disabled="!seo.canEdit" class="w-full" dir="ltr" />
        <p class="muted">{{ t('wiki.seo.canonicalHint', { url: defaultCanonical() }) }}</p>

        <label for="seo-og">{{ t('wiki.seo.ogImage') }}</label>
        <InputText id="seo-og" v-model="form.ogImageUrl" :disabled="!seo.canEdit" class="w-full" dir="ltr" />

        <label class="check" for="seo-noarchive">
          <Checkbox v-model="form.robotsNoArchive" binary input-id="seo-noarchive" :disabled="!seo.canEdit" />
          <span>{{ t('wiki.seo.noArchive') }}</span>
        </label>
      </div>
    </template>
    <template #footer>
      <Button :label="t('common.cancel')" severity="secondary" @click="emit('update:visible', false)" />
      <Button v-if="seo?.canEdit" :label="t('common.save')" :loading="saving" @click="save" />
    </template>
  </Dialog>
</template>

<style scoped>
.muted { color: var(--raavi-text-muted); font-size: 0.85rem; margin: 0 0 var(--raavi-space-2); }
.muted.warn { color: var(--raavi-warning-text, #a66a00); }
.form { display: grid; gap: var(--raavi-space-2); margin-block-start: var(--raavi-space-2); }
.check { display: flex; align-items: center; gap: var(--raavi-space-2); }
.w-full { inline-size: 100%; }
.preview { border: 1px solid var(--raavi-border); border-radius: var(--raavi-radius-sm); padding: var(--raavi-space-3); margin-block-end: var(--raavi-space-3); display: grid; gap: var(--raavi-space-3); }
.preview__label { margin: 0; font-size: 0.85rem; color: var(--raavi-text-muted); }
.preview__serp-title { margin: 0; font-size: 1.1rem; color: var(--raavi-primary, #3b82f6); overflow-wrap: anywhere; }
.preview__serp-url { margin: 0.15rem 0; font-size: 0.8rem; color: var(--raavi-text-muted); overflow-wrap: anywhere; }
.preview__serp-desc { margin: 0; font-size: 0.85rem; color: var(--raavi-text-muted); overflow-wrap: anywhere; }
.preview__social { border-block-start: 1px dashed var(--raavi-border); padding-block-start: var(--raavi-space-2); }
.preview__card-title { margin: 0; font-weight: 600; overflow-wrap: anywhere; }
.preview__card-desc { margin: 0.25rem 0 0; font-size: 0.85rem; color: var(--raavi-text-muted); overflow-wrap: anywhere; }
</style>