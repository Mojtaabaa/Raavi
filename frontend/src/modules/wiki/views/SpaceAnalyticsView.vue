<script setup lang="ts">
import { onMounted, ref } from 'vue'
import { useI18n } from 'vue-i18n'
import { useRoute } from 'vue-router'
import { useToast } from 'primevue/usetoast'
import Button from 'primevue/button'
import { wikiApi } from '@/core/api/wiki'
import { useCrumbsStore } from '@/stores/crumbs'
import { spaceTrail } from '@/core/navigation/trail'
import { useSpaceContext } from '../spaceContext'

const { t } = useI18n()
const route = useRoute()
const toast = useToast()
const crumbs = useCrumbsStore()
const ctx = useSpaceContext()

type PopularPage = { contentId: string; title: string | null; spaceKey: string | null; views: number }

const popular = ref<PopularPage[]>([])
const loading = ref(true)
const days = ref(30)

const DAYS_OPTIONS = [7, 14, 30, 90]

async function load() {
  loading.value = true
  try {
    popular.value = await wikiApi.popularPages(String(route.params.key), days.value)
    const s = ctx.space.value
    if (s) crumbs.set(spaceTrail(s, t, { label: t('wiki.analytics.nav') }))
  } catch (e) {
    toast.add({ severity: 'error', summary: String(e), life: 5000 })
  } finally {
    loading.value = false
  }
}

onMounted(load)

function maxViews() {
  return popular.value.reduce((m, p) => Math.max(m, p.views), 1)
}
</script>

<template>
  <div class="space-analytics">
    <header class="analytics-head">
      <h2>{{ t('wiki.analytics.nav') }}</h2>
      <div class="period-picker">
        <span class="muted">{{ t('wiki.analytics.period') }}</span>
        <Button
          v-for="d in DAYS_OPTIONS"
          :key="d"
          size="small"
          :severity="days === d ? 'primary' : 'secondary'"
          :outlined="days !== d"
          :label="`${d}d`"
          @click="days = d; load()"
        />
      </div>
    </header>

    <p v-if="loading" class="muted" role="status" aria-busy="true">{{ t('common.loading') }}</p>

    <section v-else-if="popular.length === 0" class="empty">
      <i class="pi pi-chart-bar" aria-hidden="true" />
      <p class="muted">{{ t('wiki.analytics.empty') }}</p>
    </section>

    <section v-else class="popular-section">
      <h3 class="section-title">{{ t('wiki.analytics.popularPages', { days }) }}</h3>
      <div class="popular-table">
        <div class="table-head">
          <span>{{ t('wiki.analytics.page') }}</span>
          <span>{{ t('wiki.analytics.views') }}</span>
        </div>
        <div v-for="(item, i) in popular" :key="item.contentId" class="table-row">
          <span class="rank muted">{{ i + 1 }}</span>
          <RouterLink
            v-if="item.spaceKey"
            :to="{ name: 'page', params: { key: item.spaceKey, id: item.contentId } }"
            class="page-link"
          >{{ item.title || t('wiki.unknownPage') }}</RouterLink>
          <span v-else class="page-link muted">{{ item.title || t('wiki.unknownPage') }}</span>
          <span class="views-wrap">
            <span class="bar-bg">
              <span class="bar-fill" :style="{ width: `${Math.round((item.views / maxViews()) * 100)}%` }" />
            </span>
            <span class="views-num">{{ item.views.toLocaleString() }}</span>
          </span>
        </div>
      </div>
    </section>
  </div>
</template>

<style scoped>
.space-analytics { padding: var(--raavi-space-4) 0; display: grid; gap: var(--raavi-space-4); }
.analytics-head { display: flex; align-items: center; justify-content: space-between; gap: var(--raavi-space-3); flex-wrap: wrap; }
.analytics-head h2 { margin: 0; }
.period-picker { display: flex; align-items: center; gap: var(--raavi-space-1); }
.section-title { margin: 0; font-size: 1rem; color: var(--raavi-text-secondary); }
.popular-table { display: grid; gap: 2px; }
.table-head { display: grid; grid-template-columns: 2rem minmax(0, 1fr) 14rem; gap: var(--raavi-space-3); padding: var(--raavi-space-1) var(--raavi-space-2); font-size: 0.8rem; font-weight: 600; color: var(--raavi-text-muted); text-transform: uppercase; border-block-end: 1px solid var(--raavi-border); }
.table-row { display: grid; grid-template-columns: 2rem minmax(0, 1fr) 14rem; gap: var(--raavi-space-3); align-items: center; padding: var(--raavi-space-2); border-radius: var(--raavi-radius-sm); }
.table-row:hover { background: var(--raavi-hover); }
.rank { font-size: 0.85rem; text-align: end; }
.page-link { overflow: hidden; text-overflow: ellipsis; white-space: nowrap; color: var(--raavi-text); text-decoration: none; }
.page-link:hover { color: var(--p-primary-color); text-decoration: underline; }
.views-wrap { display: flex; align-items: center; gap: var(--raavi-space-2); }
.bar-bg { flex: 1; height: 8px; background: var(--raavi-border); border-radius: 4px; overflow: hidden; }
.bar-fill { display: block; height: 100%; background: var(--p-primary-color); border-radius: 4px; transition: width 0.3s; }
.views-num { font-size: 0.85rem; min-inline-size: 4rem; text-align: end; font-variant-numeric: tabular-nums; color: var(--raavi-text-secondary); }
.empty { display: flex; flex-direction: column; align-items: center; gap: var(--raavi-space-3); padding: var(--raavi-space-6); color: var(--raavi-text-muted); }
.empty .pi { font-size: 2.5rem; }
@media (max-width: 600px) {
  .table-head, .table-row { grid-template-columns: 1.5rem minmax(0, 1fr) 6rem; }
}
</style>
