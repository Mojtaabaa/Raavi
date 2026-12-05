<script setup lang="ts">
import { computed, onBeforeUnmount, onMounted, ref } from 'vue'
import { useI18n } from 'vue-i18n'
import Card from 'primevue/card'
import Button from 'primevue/button'
import Tag from 'primevue/tag'
import Dialog from 'primevue/dialog'
import Checkbox from 'primevue/checkbox'
import { contentRoute, wikiApi, type Activity, type ContentListItem, type SpaceSummary } from '@/core/api/wiki'
import { listFavoritePages, listRecentPages, type PinnedPage } from '../pagePinsStorage'
import { ensureFavoritePagesSynced, removeFavoritePageRemote } from '../pageFavoriteSync'
import { tasksApi, type Task } from '@/core/api/tasks'
import { calendarApi, type Occurrence } from '@/core/api/calendar'
import { approvalsApi, type Approval } from '@/core/api/approvals'
import { agentOperationsApi, type AgentOperation } from '@/core/api/agent-operations'
import { notificationsApi } from '@/core/api/comments'
import { useHostStore } from '@/stores/host'
import { useLocaleStore } from '@/stores/locale'
import { useAuthStore } from '@/stores/auth'
import { useFeatureStore } from '@/stores/features'
import ActivityList from '../components/ActivityList.vue'
import ActivityChart from '../components/ActivityChart.vue'
import { formatDate } from '@/core/i18n/locales'
import {
  HOME_WIDGET_IDS,
  loadHomeLayout,
  type HomeWidgetId,
} from '../homeLayoutStorage'
import { saveHomeLayoutRemote, syncHomeLayout } from '../homeLayoutSync'
import { syncRecentPages } from '../pageRecentSync'
import { listCaptures, type QuickCapture } from '@/modules/capture/quickCaptureStorage'
import { syncCaptures } from '@/modules/capture/captureSync'
import { useRouter } from 'vue-router'
import { useToast } from 'primevue/usetoast'
import { aiApi } from '@/core/api/ai'
import { errorMessage } from '@/core/api/errors'

const { t, te } = useI18n()
const toast = useToast()
const router = useRouter()
const host = useHostStore()
const locale = useLocaleStore()
const auth = useAuthStore()
const features = useFeatureStore()

const spaces = ref<SpaceSummary[]>([])
const activity = ref<Activity[]>([])
const drafts = ref<ContentListItem[]>([])
const reviewDue = ref<ContentListItem[]>([])
const myTasks = ref<Task[]>([])
const upcomingMeetings = ref<Occurrence[]>([])
const approvalInbox = ref<Approval[]>([])
const agentPending = ref<AgentOperation[]>([])
const unreadNotifications = ref(0)
const loading = ref(true)
const recentPages = ref<PinnedPage[]>([])
const favoritePages = ref<PinnedPage[]>([])
const pendingCaptures = ref<QuickCapture[]>([])
const layout = ref(loadHomeLayout(host.tenant?.slug, auth.me?.id))
const layoutOpen = ref(false)
const layoutDraft = ref({ ...layout.value })
const aiAvailable = ref(false)
const briefingText = ref<string | null>(null)
const briefingBusy = ref(false)

function briefingCacheKey() {
  const slug = host.tenant?.slug
  const uid = auth.me?.id
  if (!slug || !uid) return null
  return `raavi.briefing.${slug}.${uid}.${todayYmd()}`
}

function loadBriefingFromCache() {
  const key = briefingCacheKey()
  if (!key || typeof sessionStorage === 'undefined') return
  try {
    const raw = sessionStorage.getItem(key)
    briefingText.value = raw?.trim() ? raw : null
  } catch {
    briefingText.value = null
  }
}

function saveBriefingToCache(text: string) {
  const key = briefingCacheKey()
  if (!key || typeof sessionStorage === 'undefined') return
  try {
    sessionStorage.setItem(key, text)
  } catch {
    /* quota */
  }
}

async function generateBriefing() {
  if (briefingBusy.value || !aiAvailable.value) return
  briefingBusy.value = true
  try {
    const answer = await aiApi.dailyBriefing(locale.locale)
    briefingText.value = answer.text.trim()
    saveBriefingToCache(briefingText.value)
  } catch (e) {
    toast.add({ severity: 'error', summary: errorMessage(e, t, te), life: 6000 })
  } finally {
    briefingBusy.value = false
  }
}

function show(id: HomeWidgetId) {
  return layout.value[id]
}

function openLayoutEditor() {
  layoutDraft.value = { ...layout.value }
  layoutOpen.value = true
}

async function applyLayout() {
  layout.value = { ...layoutDraft.value }
  layoutOpen.value = false
  layout.value = await saveHomeLayoutRemote(host.tenant?.slug, auth.me?.id, layout.value)
}

function refreshPinned() {
  recentPages.value = listRecentPages(host.tenant?.slug, auth.me?.id)
  favoritePages.value = listFavoritePages(host.tenant?.slug, auth.me?.id)
  pendingCaptures.value = listCaptures(host.tenant?.slug, auth.me?.id).slice(0, 8)
}

function openCaptureQueue() {
  if (features.on('Wiki')) void router.push({ name: 'knowledge-queue' })
  else void router.push({ name: 'inbox', query: { filter: 'captures' } })
}

async function dropFavorite(page: PinnedPage) {
  await removeFavoritePageRemote(host.tenant?.slug, auth.me?.id, page.id)
  refreshPinned()
}

const todayYmd = () => {
  const d = new Date()
  return d.toISOString().slice(0, 10)
}

const overdueTasks = computed(() => myTasks.value.filter((x) => x.isOverdue).slice(0, 8))
const dueTodayTasks = computed(() =>
  myTasks.value.filter((x) => x.dueDate === todayYmd() && !x.isOverdue).slice(0, 8),
)
const upcomingTasks = computed(() => {
  const today = todayYmd()
  return myTasks.value
    .filter((x) => x.dueDate && x.dueDate > today && !x.isOverdue)
    .sort((a, b) => (a.dueDate ?? '').localeCompare(b.dueDate ?? ''))
    .slice(0, 8)
})

/** Tenant welcome message — plain text, rendered with interpolation (never v-html). */
const welcome = computed(() => {
  const b = host.tenant?.branding
  if (!b) return null
  return (locale.locale === 'fa' ? b.welcomeMessageFa : b.welcomeMessageEn) ?? b.welcomeMessageFa ?? b.welcomeMessageEn
})

function taskDueLabel(task: Task) {
  if (!task.dueDate) return ''
  return formatDate(`${task.dueDate}T00:00:00Z`, locale.locale, { dateStyle: 'medium', timeZone: 'UTC' })
}

function occurrenceWhen(o: Occurrence) {
  if (o.allDay) return formatDate(o.startDate, locale.locale, { dateStyle: 'medium' })
  const iso = o.startUtc ?? `${o.startDate}T${o.startTime ?? '00:00'}`
  return formatDate(iso, locale.locale, { dateStyle: 'medium', timeStyle: 'short' })
}

onMounted(async () => {
  window.addEventListener('raavi:capture-saved', refreshPinned)
  layout.value = await syncHomeLayout(host.tenant?.slug, auth.me?.id)
  void aiApi.status().then((s) => (aiAvailable.value = s.available)).catch(() => (aiAvailable.value = false))
  loadBriefingFromCache()
  try {
    const jobs: Promise<unknown>[] = [
      wikiApi.spaces().then((v) => (spaces.value = v)),
      wikiApi.activity().then((v) => (activity.value = v)),
      wikiApi.myDrafts().then((v) => (drafts.value = v)).catch(() => (drafts.value = [])),
      wikiApi.reviewDue({ ownerUserId: auth.me?.id, take: 20 }).then((v) => (reviewDue.value = v)).catch(() => (reviewDue.value = [])),
      notificationsApi.unreadCount().then((v) => (unreadNotifications.value = v.count)).catch(() => (unreadNotifications.value = 0)),
    ]
    if (features.on('Tasks')) {
      jobs.push(tasksApi.mine('Open').then((v) => (myTasks.value = v)).catch(() => (myTasks.value = [])))
      jobs.push(approvalsApi.list('inbox').then((v) => (approvalInbox.value = v.slice(0, 8))).catch(() => (approvalInbox.value = [])))
    }
    if (features.on('Calendar')) {
      const from = todayYmd()
      const end = new Date()
      end.setDate(end.getDate() + 7)
      const to = end.toISOString().slice(0, 10)
      jobs.push(
        calendarApi
          .occurrences(null, from, to, undefined, undefined, 'Meeting')
          .then((v) => (upcomingMeetings.value = v.slice(0, 8)))
          .catch(() => (upcomingMeetings.value = [])),
      )
    }
    jobs.push(
      agentOperationsApi.list('PendingApproval', 0, 8).then((r) => (agentPending.value = r.items)).catch(() => (agentPending.value = [])),
    )
    await Promise.all(jobs)
    await Promise.all([
      ensureFavoritePagesSynced(host.tenant?.slug, auth.me?.id),
      syncCaptures(host.tenant?.slug, auth.me?.id),
      syncRecentPages(host.tenant?.slug, auth.me?.id),
    ])
    refreshPinned()
  } catch {
    spaces.value = []
    activity.value = []
    reviewDue.value = []
  } finally {
    loading.value = false
  }
})
onBeforeUnmount(() => window.removeEventListener('raavi:capture-saved', refreshPinned))
</script>

<template>
  <section class="home" data-testid="home-my-day">
    <header class="home-head">
      <div>
        <h1>{{ t('wiki.home.greeting', { name: auth.me?.displayName ?? '' }) }}</h1>
        <p v-if="welcome" class="welcome" data-testid="welcome">{{ welcome }}</p>
      </div>
      <Button
        text
        size="small"
        icon="pi pi-sliders-h"
        :label="t('wiki.home.customize')"
        data-testid="home-customize"
        @click="openLayoutEditor"
      />
    </header>

    <nav v-if="features.on('Wiki')" class="home-quick" :aria-label="t('wiki.home.quickNav')">
      <Button as="router-link" :to="{ name: 'search' }" size="small" icon="pi pi-sparkles" :label="t('wiki.home.quickSearch')" />
      <Button as="router-link" :to="{ name: 'knowledge-queue' }" size="small" icon="pi pi-globe" :label="t('wiki.home.quickQueue')" />
      <Button as="router-link" :to="{ name: 'collections' }" size="small" icon="pi pi-folder" :label="t('wiki.home.quickCollections')" />
      <Button as="router-link" :to="{ name: 'decisions-hub' }" size="small" icon="pi pi-book" :label="t('wiki.home.quickDecisions')" />
    </nav>

    <ActivityChart v-if="show('activityChart')" />

    <section
      v-if="show('myDay') && (features.on('Tasks') || features.on('Calendar') || agentPending.length || unreadNotifications)"
      class="my-day"
      aria-labelledby="my-day-title"
    >
      <div class="my-day-head">
        <h2 id="my-day-title" class="section-title">{{ t('wiki.home.myDay') }}</h2>
        <Button as="router-link" :to="{ name: 'inbox' }" text size="small" :label="t('inbox.openFull')" data-testid="home-open-inbox" />
      </div>
      <div class="my-day-grid">
        <Card v-if="features.on('Tasks') && (overdueTasks.length || dueTodayTasks.length)" data-testid="home-overdue-tasks">
          <template #title>
            <div class="card-title">
              <span>{{ t('wiki.home.overdueTasks') }}</span>
              <Button as="router-link" :to="{ name: 'tasks' }" text size="small" :label="t('wiki.home.openTasks')" />
            </div>
          </template>
          <template #content>
            <ul class="link-list">
              <li v-for="task in overdueTasks" :key="task.id">
                <RouterLink :to="{ name: 'space-tasks', params: { key: task.spaceKey } }" dir="auto">{{ task.title }}</RouterLink>
                <Tag severity="danger" :value="taskDueLabel(task)" class="tag" />
              </li>
              <li v-for="task in dueTodayTasks" :key="task.id">
                <RouterLink :to="{ name: 'space-tasks', params: { key: task.spaceKey } }" dir="auto">{{ task.title }}</RouterLink>
                <Tag severity="info" :value="t('wiki.home.dueToday')" class="tag" />
              </li>
            </ul>
          </template>
        </Card>

        <Card v-if="features.on('Tasks') && upcomingTasks.length" data-testid="home-upcoming-tasks">
          <template #title>
            <div class="card-title">
              <span>{{ t('wiki.home.upcomingTasks') }}</span>
              <Button as="router-link" :to="{ name: 'tasks' }" text size="small" :label="t('wiki.home.openTasks')" />
            </div>
          </template>
          <template #content>
            <ul class="link-list">
              <li v-for="task in upcomingTasks" :key="task.id">
                <RouterLink :to="{ name: 'space-tasks', params: { key: task.spaceKey } }" dir="auto">{{ task.title }}</RouterLink>
                <small class="muted">{{ taskDueLabel(task) }}</small>
              </li>
            </ul>
          </template>
        </Card>

        <Card v-if="features.on('Calendar') && upcomingMeetings.length" data-testid="home-upcoming-meetings">
          <template #title>
            <div class="card-title">
              <span>{{ t('wiki.home.upcomingMeetings') }}</span>
              <Button as="router-link" :to="{ name: 'calendar' }" text size="small" :label="t('wiki.home.openCalendar')" />
            </div>
          </template>
          <template #content>
            <ul class="link-list">
              <li v-for="(o, i) in upcomingMeetings" :key="`${o.eventId}-${i}`">
                <RouterLink
                  v-if="o.spaceKey"
                  :to="{ name: 'space-calendar', params: { key: o.spaceKey } }"
                  dir="auto"
                >{{ o.title }}</RouterLink>
                <span v-else dir="auto">{{ o.title }}</span>
                <small class="muted">{{ occurrenceWhen(o) }}</small>
              </li>
            </ul>
          </template>
        </Card>

        <Card v-if="approvalInbox.length" data-testid="home-approvals">
          <template #title>
            <div class="card-title">
              <span>{{ t('wiki.home.pendingApprovals') }}</span>
              <Button as="router-link" :to="{ name: 'approvals' }" text size="small" :label="t('wiki.home.openApprovals')" />
            </div>
          </template>
          <template #content>
            <ul class="link-list">
              <li v-for="a in approvalInbox" :key="a.id">
                <RouterLink :to="{ name: 'page', params: { key: a.spaceKey, id: a.contentId } }" dir="auto">{{ a.contentTitle }}</RouterLink>
              </li>
            </ul>
          </template>
        </Card>

        <Card v-if="agentPending.length" data-testid="home-agent-approvals">
          <template #title>
            <div class="card-title">
              <span>{{ t('wiki.home.agentApprovals') }}</span>
              <Button as="router-link" :to="{ name: 'agent-approvals' }" text size="small" :label="t('wiki.home.review')" />
            </div>
          </template>
          <template #content>
            <ul class="link-list">
              <li v-for="op in agentPending" :key="op.id">
                <RouterLink :to="{ name: 'agent-approvals' }" dir="auto">{{ op.summary }}</RouterLink>
              </li>
            </ul>
          </template>
        </Card>

        <Card v-if="unreadNotifications > 0" data-testid="home-notifications">
          <template #title>{{ t('wiki.home.unreadNotifications') }}</template>
          <template #content>
            <p class="muted">{{ t('wiki.home.unreadCount', { n: unreadNotifications }) }}</p>
            <p class="muted small">{{ t('wiki.home.notificationsBellHint') }}</p>
          </template>
        </Card>
      </div>
    </section>

    <Card v-if="show('aiBriefing') && aiAvailable" data-testid="home-ai-briefing">
      <template #title>
        <div class="card-title">
          <span><i class="pi pi-sparkles" aria-hidden="true" /> {{ t('wiki.home.aiBriefing') }}</span>
          <Button
            size="small"
            text
            icon="pi pi-refresh"
            :loading="briefingBusy"
            :label="briefingText ? t('wiki.home.aiBriefingRefresh') : t('wiki.home.aiBriefingGenerate')"
            data-testid="home-briefing-generate"
            @click="generateBriefing"
          />
        </div>
      </template>
      <template #content>
        <p class="muted small">{{ t('wiki.home.aiBriefingIntro') }}</p>
        <p v-if="briefingText" class="briefing-body" dir="auto">{{ briefingText }}</p>
        <p v-else class="muted">{{ t('wiki.home.aiBriefingEmpty') }}</p>
      </template>
    </Card>

    <div class="columns">
      <Card v-if="show('spaces')">
        <template #title>
          <div class="card-title">
            <span>{{ t('wiki.home.spaces') }}</span>
            <Button as="router-link" :to="{ name: 'spaces' }" text size="small" :label="t('wiki.home.allSpaces')" />
          </div>
        </template>
        <template #content>
          <p v-if="!loading && spaces.length === 0" class="muted">{{ t('wiki.home.noSpaces') }}</p>
          <ul class="spaces">
            <li v-for="s in spaces.slice(0, 12)" :key="s.id">
              <RouterLink :to="{ name: 'space', params: { key: s.key } }" class="space">
                <span class="avatar" aria-hidden="true">{{ s.name.slice(0, 1) }}</span>
                <span class="name">{{ s.name }}</span>
                <small class="muted">{{ s.key }}</small>
              </RouterLink>
            </li>
          </ul>
        </template>
      </Card>

      <Card v-if="show('captures') && pendingCaptures.length" data-testid="home-captures">
        <template #title>
          <div class="card-title">
            <span>{{ t('capture.queueTitle') }}</span>
            <Button text size="small" :label="t('capture.openQueue')" @click="openCaptureQueue" />
          </div>
        </template>
        <template #content>
          <ul class="spaces">
            <li v-for="c in pendingCaptures" :key="c.id">
              <span dir="auto">{{ c.title }}</span>
              <small class="muted"> · {{ t(`capture.kinds.${c.kind}`) }}</small>
            </li>
          </ul>
        </template>
      </Card>

      <Card v-if="show('favorites') && favoritePages.length" data-testid="home-favorites">
        <template #title>{{ t('wiki.home.favoritePages') }}</template>
        <template #content>
          <ul class="spaces">
            <li v-for="p in favoritePages" :key="p.id" class="pin-row">
              <RouterLink :to="contentRoute(p)" dir="auto">{{ p.title }}</RouterLink>
              <small class="muted"> · {{ p.spaceKey }}</small>
              <Button
                icon="pi pi-star-fill"
                text
                rounded
                severity="secondary"
                size="small"
                :aria-label="t('wiki.page.removeFavorite')"
                @click="dropFavorite(p)"
              />
            </li>
          </ul>
        </template>
      </Card>

      <Card v-if="show('recent') && recentPages.length" data-testid="home-recent">
        <template #title>{{ t('wiki.home.recentPages') }}</template>
        <template #content>
          <ul class="spaces">
            <li v-for="p in recentPages" :key="p.id">
              <RouterLink :to="contentRoute(p)" dir="auto">{{ p.title }}</RouterLink>
              <small class="muted"> · {{ p.spaceKey }}</small>
            </li>
          </ul>
        </template>
      </Card>

      <Card v-if="show('recent') && !loading && !recentPages.length && !favoritePages.length" data-testid="home-recent-hint">
        <template #title>{{ t('wiki.home.recentPages') }}</template>
        <template #content>
          <p class="muted">{{ t('wiki.home.noRecentPages') }}</p>
        </template>
      </Card>

      <Card v-if="show('drafts') && drafts.length">
        <template #title>{{ t('wiki.home.myDrafts') }}</template>
        <template #content>
          <ul class="spaces">
            <li v-for="d in drafts" :key="d.id">
              <RouterLink :to="{ name: 'page-edit', params: { key: d.spaceKey, id: d.id } }" dir="auto">{{ d.title }}</RouterLink>
              <small class="muted"> · {{ d.spaceName }}</small>
            </li>
          </ul>
        </template>
      </Card>

      <Card v-if="show('reviewDue') && reviewDue.length" data-testid="review-due">
        <template #title>{{ t('wiki.home.reviewDue') }}</template>
        <template #content>
          <ul class="spaces">
            <li v-for="r in reviewDue" :key="r.id">
              <RouterLink :to="{ name: 'page', params: { key: r.spaceKey, id: r.id, slug: r.slug || undefined } }" dir="auto">{{ r.title }}</RouterLink>
              <small class="muted"> · {{ r.spaceName }}</small>
            </li>
          </ul>
        </template>
      </Card>

      <Card v-if="show('recentActivity')">
        <template #title>{{ t('wiki.home.recentActivity') }}</template>
        <template #content><ActivityList :items="activity" show-space /></template>
      </Card>
    </div>

    <Dialog v-model:visible="layoutOpen" modal :header="t('wiki.home.customizeTitle')" :style="{ inlineSize: 'min(22rem, 95vw)' }">
      <p class="muted layout-intro">{{ t('wiki.home.customizeIntro') }}</p>
      <ul class="layout-list">
        <li v-for="id in HOME_WIDGET_IDS" :key="id">
          <label>
            <Checkbox v-model="layoutDraft[id]" binary :input-id="`hw-${id}`" />
            <span>{{ t(`wiki.home.widgets.${id}`) }}</span>
          </label>
        </li>
      </ul>
      <template #footer>
        <Button :label="t('common.cancel')" text @click="layoutOpen = false" />
        <Button :label="t('common.save')" data-testid="home-layout-save" @click="applyLayout" />
      </template>
    </Dialog>
  </section>
</template>

<style scoped>
.home { max-inline-size: var(--raavi-content-max); margin-inline: auto; display: grid; gap: var(--raavi-space-4); }
.home-head { display: flex; align-items: flex-start; justify-content: space-between; gap: var(--raavi-space-2); flex-wrap: wrap; }
h1 { margin: 0; font-size: 1.5rem; }
.layout-intro { margin-block-start: 0; }
.layout-list { list-style: none; margin: var(--raavi-space-2) 0 0; padding: 0; display: grid; gap: var(--raavi-space-2); }
.layout-list label { display: flex; align-items: center; gap: var(--raavi-space-2); cursor: pointer; }
.section-title { margin: 0; font-size: 1.125rem; }
.welcome { margin: var(--raavi-space-2) 0 0; color: var(--raavi-text-muted); white-space: pre-wrap; }
.my-day { display: grid; gap: var(--raavi-space-3); }
.my-day-head { display: flex; align-items: center; justify-content: space-between; gap: var(--raavi-space-2); flex-wrap: wrap; }
.my-day-grid { display: grid; grid-template-columns: repeat(auto-fit, minmax(16rem, 1fr)); gap: var(--raavi-space-3); }
.columns { display: grid; grid-template-columns: minmax(0, 1fr) minmax(0, 1fr); gap: var(--raavi-space-4); }
@media (max-width: 900px) { .columns { grid-template-columns: minmax(0, 1fr); } }
.card-title { display: flex; align-items: center; justify-content: space-between; gap: var(--raavi-space-2); }
.spaces, .link-list { list-style: none; margin: 0; padding: 0; display: grid; gap: var(--raavi-space-2); }
.link-list li { display: flex; flex-wrap: wrap; align-items: center; gap: var(--raavi-space-2); }
.pin-row { display: flex; flex-wrap: wrap; align-items: center; gap: var(--raavi-space-1); }
.tag { flex-shrink: 0; }
.space { display: flex; align-items: center; gap: var(--raavi-space-2); text-decoration: none; color: inherit; padding: var(--raavi-space-1); border-radius: var(--raavi-radius-sm); }
.space:hover { background: var(--p-primary-50, rgba(0, 0, 0, 0.04)); }
.avatar { display: grid; place-items: center; inline-size: 2rem; block-size: 2rem; border-radius: var(--raavi-radius-sm); background: var(--p-primary-color); color: var(--p-primary-contrast-color); font-weight: 700; }
.name { font-weight: 600; flex: 1; }
.home-quick {
  display: flex;
  flex-wrap: wrap;
  gap: 0.5rem;
  margin-block-end: var(--raavi-space-3);
}
.muted { color: var(--raavi-text-muted); }
.small { font-size: 0.875rem; }
.briefing-body { margin: var(--raavi-space-2) 0 0; white-space: pre-wrap; line-height: 1.5; }
@media (max-width: 640px) {
  .home-head .p-button {
    flex-shrink: 0;
  }
  .my-day-grid {
    grid-template-columns: minmax(0, 1fr);
  }
  .columns {
    grid-template-columns: minmax(0, 1fr);
  }
  .card-title {
    flex-wrap: wrap;
  }
}
</style>