<script setup lang="ts">
import { RouterLink } from 'vue-router'
import type { PublicNavNode } from '@/core/api/publicDocs'

defineProps<{ spaceKey: string; node: PublicNavNode; currentSlug?: string | null; depth: number }>()
</script>

<template>
  <li>
    <RouterLink
      :to="{ name: 'public-docs-page', params: { spaceKey, slug: node.slug } }"
      :class="{ 'public-docs-nav__active': currentSlug === node.slug }"
      :style="{ paddingInlineStart: `${depth * 0.65}rem` }"
    >
      {{ node.title }}
    </RouterLink>
    <ul v-if="node.children.length" class="public-docs-nav__children">
      <PublicDocsNavBranch
        v-for="c in node.children"
        :key="c.slug"
        :space-key="spaceKey"
        :node="c"
        :current-slug="currentSlug"
        :depth="depth + 1"
      />
    </ul>
  </li>
</template>

<style scoped>
a {
  display: block;
  padding-block: 0.25rem;
  color: var(--p-text-color);
  text-decoration: none;
}
a:hover {
  color: var(--p-primary-color);
}
.public-docs-nav__active {
  font-weight: 600;
  color: var(--p-primary-color);
}
.public-docs-nav__children {
  list-style: none;
  padding: 0;
  margin: 0;
}
</style>
