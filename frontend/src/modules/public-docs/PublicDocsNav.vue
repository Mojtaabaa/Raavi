<script setup lang="ts">
import type { PublicNavNode } from '@/core/api/publicDocs'
import PublicDocsNavBranch from './PublicDocsNavBranch.vue'

defineProps<{ spaceKey: string; nodes: PublicNavNode[]; currentSlug?: string | null }>()
</script>

<template>
  <nav :aria-label="$t('publicDocs.nav')">
    <ul class="public-docs-nav">
      <PublicDocsNavBranch
        v-for="n in nodes"
        :key="n.slug"
        :space-key="spaceKey"
        :node="n"
        :current-slug="currentSlug"
        :depth="0"
      />
    </ul>
  </nav>
</template>

<style scoped>
.public-docs-nav {
  list-style: none;
  padding: 0;
  margin: 0;
  font-size: 0.9rem;
}
</style>
