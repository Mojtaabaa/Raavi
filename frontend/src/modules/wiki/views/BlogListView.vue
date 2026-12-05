<script setup lang="ts">
import { computed, inject, onMounted, ref } from 'vue'
import { useI18n } from 'vue-i18n'
import { useRouter } from 'vue-router'
import { wikiApi, type BlogPostSummary } from '@/core/api/wiki'
import { SPACE_CONTEXT } from '../spaceContext'
import Button from 'primevue/button'
import Tag from 'primevue/tag'
import AiHandoffDialog from '@/modules/handoff/components/AiHandoffDialog.vue'
import { blogPostListToHandoffText } from '@/modules/handoff/services/contentPrep'

const { t } = useI18n()
const router = useRouter()
const ctx = inject(SPACE_CONTEXT)!

const posts = ref<BlogPostSummary[]>([])
const loading = ref(true)
const page = ref(1)
const hasMore = ref(true)
const handoffOpen = ref(false)

const handoffBody = computed(() =>
  blogPostListToHandoffText(
    ctx.space.value?.name ?? t('wiki.blog.title'),
    posts.value.map((p) => ({
      title: p.title,
      createdAt: p.createdAt,
      createdByName: p.createdByName,
      featured: p.featured,
    })),
  ),
)

function blogListHandoffContent() {
  return handoffBody.value
}

async function load(reset = false) {
  if (reset) {
    page.value = 1
    posts.value = []
    hasMore.value = true
  }
  loading.value = true
  try {
    const key = ctx.space.value?.key
    if (!key) return
    const batch = await wikiApi.blogPosts(key, page.value, 20)
    posts.value = [...posts.value, ...batch]
    hasMore.value = batch.length === 20
    page.value++
  } finally {
    loading.value = false
  }
}

onMounted(() => load(true))

async function create() {
  const key = ctx.space.value?.key
  if (!key) return
  const post = await wikiApi.createBlogPost(key, { title: t('wiki.blog.newPost') })
  void router.push({ name: 'blog-post', params: { key, id: post.id } })
}

function formatDate(iso: string) {
  return new Date(iso).toLocaleDateString(undefined, { year: 'numeric', month: 'long', day: 'numeric' })
}
</script>

<template>
  <div class="blog">
    <header class="blog-header">
      <h1 class="blog-title">{{ t('wiki.blog.title') }}</h1>
      <div class="tools">
        <Button
          v-if="posts.length"
          icon="pi pi-external-link"
          text
          size="small"
          :label="t('handoff.button')"
          data-testid="blog-list-handoff"
          @click="handoffOpen = true"
        />
        <Button v-if="ctx.space.value?.rights.canCreate" icon="pi pi-plus" :label="t('wiki.blog.newPost')" size="small" @click="create" />
      </div>
    </header>
    <div v-if="loading && posts.length === 0" class="muted">{{ t('common.loading') }}</div>
    <div v-else-if="posts.length === 0" class="muted">{{ t('wiki.blog.empty') }}</div>
    <ul v-else class="post-list">
      <li v-for="p in posts" :key="p.id" class="post-card">
        <RouterLink :to="{ name: 'blog-post', params: { key: p.spaceKey, id: p.id } }" class="post-title">
          <Tag v-if="p.featured" severity="warn" :value="t('wiki.blog.featured')" class="feat-tag" />
          {{ p.title }}
        </RouterLink>
        <div class="post-meta">
          <span class="author">{{ p.createdByName ?? '—' }}</span>
          <span class="dot">·</span>
          <time :datetime="p.createdAt">{{ formatDate(p.createdAt) }}</time>
        </div>
      </li>
    </ul>
    <div v-if="hasMore && !loading && posts.length > 0" class="load-more">
      <Button text size="small" :label="t('common.loadMore')" :loading="loading" @click="load()" />
    </div>
    <AiHandoffDialog
      v-if="posts.length"
      v-model:visible="handoffOpen"
      :modes="['custom']"
      :space-key="ctx.space.value?.key"
      :content-title="t('handoff.blogListSource', { space: ctx.space.value?.name ?? '' })"
      :get-content="blogListHandoffContent"
    />
  </div>
</template>

<style scoped>
.blog { display: grid; gap: var(--raavi-space-4); }
.blog-header { display: flex; align-items: center; justify-content: space-between; gap: var(--raavi-space-3); }
.tools { display: flex; gap: var(--raavi-space-2); align-items: center; flex-wrap: wrap; }
.blog-title { margin: 0; font-size: 1.5rem; }
.muted { color: var(--raavi-text-muted); }
.post-list { list-style: none; padding: 0; margin: 0; display: grid; gap: var(--raavi-space-3); }
.post-card { padding: var(--raavi-space-3); border: 1px solid var(--raavi-border); border-radius: var(--raavi-radius); display: grid; gap: var(--raavi-space-1); }
.post-title { font-size: 1.1rem; font-weight: 600; text-decoration: none; color: inherit; display: flex; align-items: center; gap: var(--raavi-space-2); flex-wrap: wrap; }
.post-title:hover { color: var(--p-primary-color); }
.feat-tag { font-size: 0.75rem; }
.post-meta { font-size: 0.85rem; color: var(--raavi-text-muted); display: flex; gap: var(--raavi-space-2); align-items: center; }
.dot { opacity: .5; }
.load-more { text-align: center; }
</style>
