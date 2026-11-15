<script setup lang="ts">
import type { TocHeading } from './extractHeadings'

defineProps<{ headings: TocHeading[] }>()
</script>

<template>
  <nav v-if="headings.length" class="public-docs-toc" :aria-label="$t('publicDocs.toc')">
    <p class="public-docs-toc__title">{{ $t('publicDocs.toc') }}</p>
    <ul>
      <li v-for="h in headings" :key="h.id" :style="{ paddingInlineStart: `${(h.level - 1) * 0.5}rem` }">
        <a :href="`#${h.id}`">{{ h.text }}</a>
      </li>
    </ul>
  </nav>
</template>

<style scoped>
.public-docs-toc__title {
  font-weight: 600;
  font-size: 0.85rem;
  margin-block-end: 0.5rem;
}
ul {
  list-style: none;
  padding: 0;
  margin: 0;
  font-size: 0.85rem;
}
a {
  color: var(--p-text-muted-color);
  text-decoration: none;
}
a:hover {
  color: var(--p-primary-color);
}
</style>
