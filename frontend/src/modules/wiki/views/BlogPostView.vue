<script setup lang="ts">
import { onMounted, ref } from 'vue'
import { useI18n } from 'vue-i18n'
import { useRoute } from 'vue-router'
import { wikiApi, type BlogPost } from '@/core/api/wiki'
import DocumentBody from '../components/DocumentBody.vue'

const { t } = useI18n()
const route = useRoute()
const post = ref<BlogPost | null>(null)
const loading = ref(true)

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
      </div>
    </header>
    <div v-if="post.body" class="post-body">
      <DocumentBody :doc="(post.body as any)" />
    </div>
    <p v-else class="muted">{{ t('wiki.blog.noContent') }}</p>
  </div>
  <div v-else class="muted">{{ t('wiki.page.notFound') }}</div>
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
