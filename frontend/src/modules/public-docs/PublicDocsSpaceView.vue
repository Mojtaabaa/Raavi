<script setup lang="ts">
import { computed, inject, watch, type Ref } from 'vue'
import { useI18n } from 'vue-i18n'
import { useRoute, useRouter } from 'vue-router'
import type { PublicNavNode, PublicPortalConfig } from '@/core/api/publicDocs'

const route = useRoute()
const router = useRouter()
const { t } = useI18n()
const portal = inject<Ref<PublicPortalConfig | null>>('publicDocsPortal')
const navigation = inject<Ref<PublicNavNode[]>>('publicDocsNavigation')

const spaceKey = computed(() => route.params.spaceKey as string)

watch(
  () => navigation?.value,
  (nav) => {
    if (route.name !== 'public-docs-space' || !nav?.length) return
    void router.replace({ name: 'public-docs-page', params: { spaceKey: spaceKey.value, slug: nav[0]!.slug } })
  },
  { immediate: true },
)
</script>

<template>
  <div>
    <h1 class="public-docs__page-title">{{ portal?.title ?? spaceKey }}</h1>
    <p v-if="portal?.description">{{ portal.description }}</p>
    <p v-else>{{ t('publicDocs.pickPage') }}</p>
  </div>
</template>
