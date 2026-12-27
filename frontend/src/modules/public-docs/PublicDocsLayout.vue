<script setup lang="ts">
import { computed, provide, ref, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import { useRoute } from 'vue-router'
import Button from 'primevue/button'
import BrandLogo from '@/app/BrandLogo.vue'
import { ApiError } from '@/core/api/http'
import { publicDocsApi, type PublicNavNode, type PublicPortalConfig } from '@/core/api/publicDocs'
import { SUPPORTED_LOCALES, LOCALES } from '@/core/i18n/locales'
import { useLocaleStore } from '@/stores/locale'
import PublicDocsNav from './PublicDocsNav.vue'
import PublicDocsSearch from './PublicDocsSearch.vue'
import './public-docs.css'

const route = useRoute()
const { t } = useI18n()
const locale = useLocaleStore()

const spaceKey = computed(() => (typeof route.params.spaceKey === 'string' ? route.params.spaceKey : null))
const previewToken = computed(() => (typeof route.query.previewToken === 'string' ? route.query.previewToken : undefined))
const portal = ref<PublicPortalConfig | null>(null)
const navigation = ref<PublicNavNode[]>([])
const loadError = ref(false)
const navOpen = ref(false)

async function loadSpaceContext(key: string) {
  loadError.value = false
  try {
    portal.value = await publicDocsApi.portal(key)
    navigation.value = await publicDocsApi.navigation(key)
  } catch (e) {
    if (previewToken.value && e instanceof ApiError && e.status === 404) {
      portal.value = {
        spaceKey: key,
        title: key,
        description: null,
        defaultLocale: locale.locale,
        siteName: key,
        defaultOgImageUrl: null,
        showSearch: false,
        showToc: true,
        showBreadcrumbs: true,
        showLastUpdated: true,
        portalRevision: 0,
        homePageContentId: null,
      }
      navigation.value = []
      loadError.value = false
      return
    }

    portal.value = null
    navigation.value = []
    loadError.value = e instanceof ApiError && e.status === 404
  }
}

watch(
  () => [spaceKey.value, previewToken.value] as const,
  ([key]) => {
    if (key) void loadSpaceContext(key)
    else {
      portal.value = null
      navigation.value = []
    }
  },
  { immediate: true },
)

const showNav = computed(() => !!spaceKey.value && navigation.value.length > 0)
const showSearch = computed(() => !!spaceKey.value && portal.value?.showSearch === true)
const headerTitle = computed(() => portal.value?.title ?? t('publicDocs.title'))

provide('publicDocsPortal', portal)
provide('publicDocsNavigation', navigation)

const currentSlug = computed(() => (typeof route.params.slug === 'string' ? route.params.slug : null))
</script>

<template>
  <div class="public-docs">
    <header class="public-docs__header">
      <RouterLink :to="{ name: 'public-docs-home' }" class="public-docs__brand">
        <BrandLogo icon :size="28" />
        <span>{{ headerTitle }}</span>
      </RouterLink>
      <PublicDocsSearch v-if="showSearch" class="public-docs__search" :space-key="spaceKey!" />
      <div class="public-docs__header-actions" data-testid="locale-switch">
        <Button
          v-for="code in SUPPORTED_LOCALES"
          :key="code"
          :label="LOCALES[code].nativeName"
          size="small"
          :outlined="locale.locale !== code"
          :aria-pressed="locale.locale === code"
          @click="locale.setLocale(code)"
        />
      </div>
    </header>

    <div v-if="spaceKey && loadError" class="public-docs__shell">
      <main class="public-docs__main">
        <h1>{{ t('publicDocs.notFound') }}</h1>
        <p>{{ t('publicDocs.notFoundHint') }}</p>
      </main>
    </div>

    <div
      v-else-if="spaceKey"
      class="public-docs__shell"
      :class="{ 'public-docs__shell--with-nav': showNav }"
    >
      <Button
        v-if="showNav"
        class="public-docs__nav-toggle"
        type="button"
        :label="navOpen ? t('publicDocs.hideNav') : t('publicDocs.showNav')"
        size="small"
        outlined
        @click="navOpen = !navOpen"
      />
      <aside v-if="showNav" class="public-docs__nav" :class="{ 'public-docs__nav--open': navOpen }">
        <PublicDocsNav :space-key="spaceKey" :nodes="navigation" :current-slug="currentSlug" />
      </aside>
      <main id="public-docs-main" class="public-docs__main">
        <RouterView />
      </main>
    </div>

    <div v-else class="public-docs__shell">
      <main class="public-docs__main">
        <RouterView />
      </main>
    </div>
  </div>
</template>
