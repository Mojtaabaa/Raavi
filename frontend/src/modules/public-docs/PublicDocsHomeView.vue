<script setup lang="ts">
import { onMounted, ref } from 'vue'
import { useI18n } from 'vue-i18n'
import { RouterLink } from 'vue-router'
import { publicDocsApi, type PublicSpaceListItem } from '@/core/api/publicDocs'

const { t } = useI18n()
const spaces = ref<PublicSpaceListItem[]>([])
const loading = ref(true)

onMounted(async () => {
  try {
    spaces.value = await publicDocsApi.listSpaces()
  } finally {
    loading.value = false
  }
})
</script>

<template>
  <div>
    <h1 class="public-docs__page-title">{{ t('publicDocs.title') }}</h1>
    <p v-if="!loading && !spaces.length">{{ t('publicDocs.noSpaces') }}</p>
    <p v-else-if="loading">{{ t('common.loading') }}</p>
    <ul v-else class="public-docs-spaces">
      <li v-for="s in spaces" :key="s.key">
        <RouterLink :to="{ name: 'public-docs-space', params: { spaceKey: s.key } }">{{ s.name }}</RouterLink>
        <p v-if="s.description" class="public-docs-spaces__desc">{{ s.description }}</p>
      </li>
    </ul>
  </div>
</template>

<style scoped>
.public-docs-spaces {
  list-style: none;
  padding: 0;
  display: grid;
  gap: 1rem;
}
.public-docs-spaces a {
  font-weight: 600;
  color: var(--p-primary-color);
  text-decoration: none;
}
.public-docs-spaces__desc {
  margin: 0.25rem 0 0;
  color: var(--p-text-muted-color);
  font-size: 0.9rem;
}
</style>
