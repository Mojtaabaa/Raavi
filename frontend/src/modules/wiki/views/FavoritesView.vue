<script setup lang="ts">
import { onMounted, ref } from 'vue'
import { useI18n } from 'vue-i18n'
import { RouterLink } from 'vue-router'
import Button from 'primevue/button'
import type { FavoriteWhiteboardDto } from '@/core/api/pageFavorites'
import { contentRoute } from '@/core/api/wiki'
import { loadMeFavorites, removeFavoritePageRemote } from '../pageFavoriteSync'
import type { PinnedPage } from '../pagePinsStorage'
import { useAuthStore } from '@/stores/auth'
import { useHostStore } from '@/stores/host'
import { useFeatureStore } from '@/stores/features'

const { t } = useI18n()
const auth = useAuthStore()
const host = useHostStore()
const features = useFeatureStore()

const pages = ref<PinnedPage[]>([])
const boards = ref<FavoriteWhiteboardDto[]>([])
const loading = ref(true)
const loadError = ref(false)

async function refresh() {
  const hub = await loadMeFavorites(host.tenant?.slug, auth.me?.id)
  pages.value = hub.pages
  boards.value = hub.whiteboards.sort((a, b) =>
    a.title.localeCompare(b.title, undefined, { sensitivity: 'base' }),
  )
}

async function dropPage(page: PinnedPage) {
  await removeFavoritePageRemote(host.tenant?.slug, auth.me?.id, page.id)
  await refresh()
}

onMounted(async () => {
  try {
    await refresh()
  } catch {
    loadError.value = true
  } finally {
    loading.value = false
  }
})
</script>

<template>
  <section class="page" data-testid="favorites-view">
    <header class="head">
      <h1>{{ t('favorites.title') }}</h1>
      <p class="muted">{{ t('favorites.intro') }}</p>
    </header>

    <p v-if="loadError" class="muted">{{ t('favorites.loadFailed') }}</p>

    <h2>{{ t('favorites.pages') }}</h2>
    <p v-if="!loading && !pages.length" class="muted">{{ t('favorites.noPages') }}</p>
    <ul v-else class="list">
      <li v-for="p in pages" :key="p.id" class="row">
        <RouterLink :to="contentRoute(p)" class="link" dir="auto">{{ p.title }}</RouterLink>
        <small class="muted">{{ p.spaceKey }}</small>
        <Button
          text
          rounded
          size="small"
          icon="pi pi-star-fill"
          severity="warning"
          :aria-label="t('favorites.unfavoritePage')"
          @click="dropPage(p)"
        />
      </li>
    </ul>

    <template v-if="features.on('Whiteboards')">
      <h2>{{ t('favorites.whiteboards') }}</h2>
      <p v-if="!loading && !boards.length" class="muted">{{ t('favorites.noBoards') }}</p>
      <ul v-else class="list">
        <li v-for="b in boards" :key="b.id" class="row">
          <RouterLink :to="{ name: 'whiteboard', params: { id: b.id } }" class="link" dir="auto">{{ b.title }}</RouterLink>
          <small class="muted">{{ b.spaceName }} · {{ b.spaceKey }}</small>
        </li>
      </ul>
    </template>
  </section>
</template>

<style scoped>
.head h1 {
  margin-block-end: 0.25rem;
}
.list {
  list-style: none;
  margin: 0;
  padding: 0;
}
.row {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  gap: 0.5rem;
  padding-block: 0.5rem;
  border-block-end: 1px solid var(--p-content-border-color);
}
.link {
  font-weight: 600;
  text-decoration: none;
}
.link:hover {
  text-decoration: underline;
}
</style>