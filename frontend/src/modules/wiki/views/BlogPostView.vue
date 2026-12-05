<script setup lang="ts">
import { computed, onMounted, ref } from 'vue'
import { useI18n } from 'vue-i18n'
import { useRoute } from 'vue-router'
import Button from 'primevue/button'
import { wikiApi, type BlogPost, type RaaviDoc } from '@/core/api/wiki'
import DocumentBody from '../components/DocumentBody.vue'
import AiHandoffDialog from '@/modules/handoff/components/AiHandoffDialog.vue'
import { blogPostToHandoffText, docToPlainText } from '@/modules/handoff/services/contentPrep'

const { t } = useI18n()
const route = useRoute()
const post = ref<BlogPost | null>(null)
const loading = ref(true)
const handoffOpen = ref(false)

const handoffBody = computed(() => {
  const p = post.value
  if (!p) return ''
  const bodyText = p.body ? docToPlainText(p.body as RaaviDoc) : ''
  return blogPostToHandoffText({
    title: p.title,
    createdAt: p.createdAt,
    createdByName: p.createdByName,
    bodyText,
  })
})

function blogHandoffContent() {
  return handoffBody.value
}

onMounted(async () => {
  try {
    post.value = await wikiApi.blogPost(String(route.params.id))
  } finally {
    loading.value = false
  }
})

function formatDate(iso: string) {
  return new Date(iso).toLocaleDateString(undefined, { year: 'numeric', month: 'long', day: 'numeric' })
}
</script>

<template>
  <div v-if="loading" class="muted">{{ t('common.loading') }}</div>
  <div v-else-if="post" class="blog-post">
    <header class="post-head">
      <h1 class="post-title" dir="auto">{{ post.title }}</h1>
      <div class="post-meta">
        <span class="author">{{ post.createdByName ?? '—' }}</span>
        <span class="dot">·</span>
        <time :datetime="post.createdAt">{{ formatDate(post.createdAt) }}</time>
        <Button
          icon="pi pi-external-link"
          text
          size="small"
          :label="t('handoff.button')"
          data-testid="blog-post-handoff"
          @click="handoffOpen = true"
        />
      </div>
    </header>
    <div v-if="post.body" class="post-body">
      <DocumentBody :doc="(post.body as any)" />
    </div>
    <p v-else class="muted">{{ t('wiki.blog.noContent') }}</p>
  </div>
  <div v-else class="muted">{{ t('wiki.page.notFound') }}</div>
  <AiHandoffDialog
    v-if="post"
    v-model:visible="handoffOpen"
    :modes="['page', 'custom']"
    :space-key="post.spaceKey"
    :content-title="t('handoff.blogSource', { title: post.title })"
    :get-content="blogHandoffContent"
  />
</template>

<style scoped>
.blog-post { display: grid; gap: var(--raavi-space-4); max-inline-size: 56rem; }
.post-head { display: grid; gap: var(--raavi-space-2); }
.post-title { margin: 0; font-size: 2rem; }
.post-meta { font-size: 0.9rem; color: var(--raavi-text-muted); display: flex; gap: var(--raavi-space-2); align-items: center; }
.dot { opacity: .5; }
.post-body { border-block-start: 1px solid var(--raavi-border); padding-block-start: var(--raavi-space-4); }
.muted { color: var(--raavi-text-muted); }
</style>
