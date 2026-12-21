<script setup lang="ts">
import { computed, onBeforeUnmount, onMounted, ref, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import { useRoute, useRouter } from 'vue-router'
import SelectButton from 'primevue/selectbutton'
import Button from 'primevue/button'
import Tag from 'primevue/tag'
import Select from 'primevue/select'
import type { Workspace } from '@/core/api/identity'
import { LOCALES, SUPPORTED_LOCALES, type SupportedLocale } from '@/core/i18n/locales'
import { identityApi } from '@/core/api/identity'
import { useLocaleStore } from '@/stores/locale'
import { useHostStore } from '@/stores/host'
import { useAuthStore } from '@/stores/auth'
import { useFeatureStore } from '@/stores/features'
import CommandPalette from '@/modules/wiki/components/CommandPalette.vue'
import QuickCaptureDialog from '@/modules/capture/QuickCaptureDialog.vue'
import NotificationBell from '@/modules/notifications/NotificationBell.vue'
import BrandLogo from '@/app/BrandLogo.vue'
import HelpLink from '@/app/HelpLink.vue'
import { TECHNICAL_HELP_PATH } from '@/app/helpUrls'
import Breadcrumbs from '@/app/Breadcrumbs.vue'
import ShortcutsDialog from '@/app/ShortcutsDialog.vue'
import NavDropdown, { type NavItem } from './NavDropdown.vue'
import BackToTop from '@/app/BackToTop.vue'
import WorkerStatus from '@/app/WorkerStatus.vue'
import ThemePicker from '@/app/ThemePicker.vue'
import Popover from 'primevue/popover'
import UserAvatar from '@/app/UserAvatar.vue'

const { t } = useI18n()
const router = useRouter()
const route = useRoute()
const store = useLocaleStore()
const host = useHostStore()
const auth = useAuthStore()
const features = useFeatureStore()

// The header wraps to two lines on medium screens; things that stick below it (editor toolbar, space sidebar) need its real height.
const headerEl = ref<HTMLElement | null>(null)
let headerObserver: ResizeObserver | null = null
function publishHeaderHeight() {
  const h = headerEl.value?.getBoundingClientRect().height
  if (h) document.documentElement.style.setProperty('--raavi-header-offset', `${Math.round(h)}px`)
}
onMounted(() => {
  publishHeaderHeight()
  if (typeof ResizeObserver !== 'undefined' && headerEl.value) {
    headerObserver = new ResizeObserver(publishHeaderHeight)
    headerObserver.observe(headerEl.value)
  }
})
onBeforeUnmount(() => headerObserver?.disconnect())

const themePopover = ref<InstanceType<typeof Popover> | null>(null)
const options = SUPPORTED_LOCALES.map((code) => ({ code, label: LOCALES[code].nativeName }))

const current = computed<SupportedLocale>({
  get: () => store.locale,
  set: (value) => {
    if (!value) return
    store.setLocale(value)
    // Signed-in users keep the choice in their profile (user-level preference, ADR-022 §3).
    if (auth.me) identityApi.setLocale(value).catch(() => undefined)
  },
})

/** Tenant display name in the active language; the product name on the system host. */
const brandName = computed(() => {
  const tenant = host.tenant
  if (!tenant) return t('app.name')
  return store.locale === 'fa' ? tenant.displayName.fa : tenant.displayName.en
})
const isSystemHost = computed(() => host.context?.kind === 'system')

/** Items used every day stay in the bar; the rest sit behind "More" (on narrow screens everything is in the folded menu anyway). */
const RARELY = new Set(['calendar', 'approvals', 'prompts', 'status', 'knowledge-queue', 'decisions-hub', 'incidents-hub', 'systems-hub'])
const allNav = computed<NavItem[]>(() => {
  const me = auth.me
  if (!me) return []
  if (isSystemHost.value) {
    return me.isSystemAdministrator
      ? [
          { to: { name: 'system-tenants' }, label: t('nav.tenants'), icon: 'pi pi-building' },
          { to: { name: 'system-users' }, label: t('systemUsers.title'), icon: 'pi pi-users' },
          { to: { name: 'system-email' }, label: t('email.title'), icon: 'pi pi-envelope' },
          { to: { name: 'system-errors' }, label: t('errorLog.title'), icon: 'pi pi-exclamation-triangle' },
          { href: TECHNICAL_HELP_PATH, label: t('help.technicalOpen'), icon: 'pi pi-wrench' },
        ]
      : []
  }
  return [
    ...(features.on('Wiki') ? [{ to: { name: 'home' }, label: t('nav.home'), icon: 'pi pi-home' }] : []),
    { to: { name: 'inbox' }, label: t('nav.inbox'), icon: 'pi pi-inbox' },
    ...(features.on('Wiki')
      ? [
          { to: { name: 'knowledge-queue' }, label: t('nav.knowledgeQueue'), icon: 'pi pi-globe' },
          { to: { name: 'decisions-hub' }, label: t('nav.decisions'), icon: 'pi pi-book' },
          { to: { name: 'systems-hub' }, label: t('nav.systems'), icon: 'pi pi-server' },
        ]
      : []),
    ...(features.on('Wiki') ? [{ to: { name: 'spaces' }, label: t('nav.spaces'), icon: 'pi pi-th-large' }] : []),
    ...(features.on('Tasks') ? [{ to: { name: 'tasks' }, label: t('nav.tasks'), icon: 'pi pi-check-square' }] : []),
    ...(features.on('Calendar') ? [{ to: { name: 'calendar' }, label: t('nav.calendar'), icon: 'pi pi-calendar' }] : []),
    { to: { name: 'approvals' }, label: t('nav.approvals'), icon: 'pi pi-verified' },
    ...(features.on('Wiki') ? [{ to: { name: 'search' }, label: t('smartSearch.nav'), icon: 'pi pi-sparkles' }] : []),
    { to: { name: 'prompts' }, label: t('prompts.title'), icon: 'pi pi-bookmark' },
    { to: { name: 'status' }, label: t('status.title'), icon: 'pi pi-heart' },
  ]
})

const nav = computed(() => allNav.value.filter((i) => !i.to || !RARELY.has(i.to.name)))
const moreNav = computed(() => allNav.value.filter((i) => i.to && RARELY.has(i.to.name)))

/** Administration pages of a workspace administrator: one menu instead of nine header links (the header overflowed on narrow screens). */
const adminNav = computed<NavItem[]>(() => {
  const me = auth.me
  if (!me || isSystemHost.value || !me.isTenantAdministrator) return []
  return [
    { to: { name: 'admin-members' }, label: t('nav.members'), icon: 'pi pi-users' },
    { to: { name: 'admin-groups' }, label: t('nav.groups'), icon: 'pi pi-sitemap' },
    { to: { name: 'admin-providers' }, label: t('nav.providers'), icon: 'pi pi-key' },
    ...(features.on('Wiki') ? [{ to: { name: 'admin-permissions' }, label: t('nav.permissions'), icon: 'pi pi-shield' }] : []),
    { to: { name: 'admin-branding' }, label: t('branding.title'), icon: 'pi pi-palette' },
    { to: { name: 'admin-display' }, label: t('display.title'), icon: 'pi pi-clock' },
    { to: { name: 'admin-presentation' }, label: t('presentation.title'), icon: 'pi pi-sliders-h' },
    { to: { name: 'admin-features' }, label: t('features.title'), icon: 'pi pi-sliders-h' },
    { to: { name: 'admin-ai' }, label: t('nav.ai'), icon: 'pi pi-sparkles' },
    { to: { name: 'admin-integrations' }, label: t('nav.integrations'), icon: 'pi pi-share-alt' },
    { to: { name: 'admin-connectors' }, label: t('nav.connectors'), icon: 'pi pi-github' },
    { to: { name: 'admin-messaging' }, label: t('nav.messaging'), icon: 'pi pi-comments' },
    { to: { name: 'admin-webhooks' }, label: t('nav.webhooks'), icon: 'pi pi-link' },
    { to: { name: 'admin-activity' }, label: t('activityLog.title'), icon: 'pi pi-history' },
    ...(features.on('Wiki') ? [{ to: { name: 'admin-labels' }, label: t('wiki.labels.adminTitle'), icon: 'pi pi-tags' }] : []),
    ...(features.on('Tasks')
      ? [
          { to: { name: 'admin-task-categories' }, label: t('nav.taskCategories'), icon: 'pi pi-sitemap' },
          { to: { name: 'admin-task-security' }, label: t('nav.taskSecurity'), icon: 'pi pi-shield' },
        ]
      : []),
    ...(features.on('Wiki') ? [{ to: { name: 'admin-knowledge-maintenance' }, label: t('nav.knowledgeMaintenance'), icon: 'pi pi-wrench' }] : []),
    { to: { name: 'admin-mcp' }, label: t('nav.mcpAgents'), icon: 'pi pi-android' },
    { to: { name: 'admin-export' }, label: t('nav.export'), icon: 'pi pi-download' },
    { to: { name: 'admin-migrations' }, label: t('nav.migrations'), icon: 'pi pi-cloud-download' },
    { to: { name: 'admin-path-rewrites' }, label: t('nav.pathRewrites'), icon: 'pi pi-external-link' },
    { to: { name: 'admin-handoff-providers' }, label: t('nav.handoffProviders'), icon: 'pi pi-share-alt' },
    { href: TECHNICAL_HELP_PATH, label: t('help.technicalOpen'), icon: 'pi pi-wrench' },
  ]
})
/** Workspace switcher: the signed-in user's own active workspaces (each workspace host has its own sign-in). */
const workspaces = ref<Workspace[]>([])
async function loadWorkspaces() {
  workspaces.value = auth.me && !isSystemHost.value ? await identityApi.workspaces().catch(() => []) : []
}
onMounted(loadWorkspaces)
watch(() => auth.me?.id, loadWorkspaces)
const workspaceName = (w: Workspace) => (store.locale === 'fa' ? w.displayName.fa : w.displayName.en)
function switchWorkspace(w: Workspace | null) {
  if (w && !w.isCurrent) window.location.assign(w.url)
}

/** Quick find (Ctrl/⌘+K) on tenant hosts for signed-in members. */
const paletteOpen = ref(false)
const captureOpen = ref(false)
const shortcutsOpen = ref(false)
const menuOpen = ref(false) // the navigation folds behind a button on narrow screens
watch(() => route?.fullPath, () => (menuOpen.value = false))
/** True while the person is typing somewhere: single-key shortcuts must not fire then. */
const isTyping = (t: EventTarget | null) => t instanceof HTMLElement && (t.isContentEditable || ['INPUT', 'TEXTAREA', 'SELECT'].includes(t.tagName))
const canSearch = computed(() => !!auth.me && !isSystemHost.value && features.on('Wiki'))
let goPending = false
let goTimer: ReturnType<typeof setTimeout> | null = null
function clearGoChord() {
  goPending = false
  if (goTimer) {
    clearTimeout(goTimer)
    goTimer = null
  }
}
function armGoChord() {
  clearGoChord()
  goPending = true
  goTimer = setTimeout(clearGoChord, 1200)
}
function onGlobalKey(e: KeyboardEvent) {
  if (!e.ctrlKey && !e.metaKey && !e.altKey && !isTyping(e.target)) {
    if (goPending) {
      clearGoChord()
      if (e.key === 'h' && auth.me && features.on('Wiki')) {
        e.preventDefault()
        void router.push({ name: 'home' })
        return
      }
      if (e.key === 'i' && auth.me) {
        e.preventDefault()
        void router.push({ name: 'inbox' })
        return
      }
      if (e.key === 'f' && auth.me && features.on('Wiki')) {
        e.preventDefault()
        void router.push({ name: 'favorites' })
        return
      }
      if (e.key === 'c' && auth.me && features.on('Wiki')) {
        e.preventDefault()
        void router.push({ name: 'collections' })
        return
      }
      if (e.key === 'q' && auth.me && features.on('Wiki')) {
        e.preventDefault()
        void router.push({ name: 'knowledge-queue' })
        return
      }
      if (e.key === 's' && canSearch.value) {
        e.preventDefault()
        void router.push({ name: 'search' })
        return
      }
      if (e.key === 't' && auth.me && features.on('Tasks')) {
        e.preventDefault()
        void router.push({ name: 'tasks' })
        return
      }
      if (e.key === 'd' && auth.me && features.on('Wiki')) {
        e.preventDefault()
        void router.push({ name: 'decisions-hub' })
        return
      }
    }
    if (e.key === 'g' && auth.me) {
      armGoChord()
      return
    }
    if (e.key === '?') {
      e.preventDefault()
      shortcutsOpen.value = true
      return
    }
    if (e.key === '/' && canSearch.value) {
      e.preventDefault()
      void router.push({ name: 'search' })
      return
    }
  }
  if (canSearch.value && (e.ctrlKey || e.metaKey) && e.key.toLowerCase() === 'k' && !e.shiftKey && !isTyping(e.target)) {
    e.preventDefault()
    paletteOpen.value = true
    return
  }
  if (auth.me && !isSystemHost.value && (e.ctrlKey || e.metaKey) && e.shiftKey && e.key.toLowerCase() === 'k' && !isTyping(e.target)) {
    e.preventDefault()
    captureOpen.value = true
  }
}
function onShortcutsEvent() {
  shortcutsOpen.value = true
}
function onCaptureEvent() {
  captureOpen.value = true
}
onMounted(() => {
  window.addEventListener('keydown', onGlobalKey)
  window.addEventListener('raavi:shortcuts', onShortcutsEvent)
  window.addEventListener('raavi:quick-capture', onCaptureEvent)
})
onBeforeUnmount(() => {
  window.removeEventListener('keydown', onGlobalKey)
  window.removeEventListener('raavi:shortcuts', onShortcutsEvent)
  window.removeEventListener('raavi:quick-capture', onCaptureEvent)
})

async function signOut() {
  await auth.logout()
  await router.replace(isSystemHost.value ? { name: 'system-home' } : { name: 'login' })
}
</script>

<template>
  <a class="raavi-skip-link" href="#main">{{ t('shell.skipToContent') }}</a>
  <header ref="headerEl" class="shell-header">
    <div class="brand">
      <BrandLogo icon :size="32" :src="host.logoUrl" class="brand-mark" aria-hidden="true" />
      <span class="brand-name" data-testid="brand-name">{{ brandName }}</span>
      <Tag v-if="isSystemHost" severity="secondary" :value="t('host.systemBadge')" data-testid="system-badge" />
    </div>
    <button v-if="nav.length" type="button" class="menu-toggle" :aria-expanded="menuOpen" aria-controls="main-nav" :aria-label="t('shell.menu')" data-testid="menu-toggle" @click="menuOpen = !menuOpen">
      <i :class="menuOpen ? 'pi pi-times' : 'pi pi-bars'" aria-hidden="true" /> <span>{{ t('shell.menu') }}</span>
    </button>
    <nav v-if="nav.length" id="main-nav" :class="['nav', { open: menuOpen }]" :aria-label="t('nav.main')">
      <template v-for="item in nav" :key="item.label">
        <a v-if="item.href" class="nav-link" :href="item.href" target="_blank" rel="noopener"><i :class="item.icon" aria-hidden="true" /> <span>{{ item.label }}</span></a>
        <RouterLink v-else-if="item.to" :to="item.to" class="nav-link" active-class="active">
          <i :class="item.icon" aria-hidden="true" /> <span>{{ item.label }}</span>
        </RouterLink>
      </template>
      <NavDropdown v-if="moreNav.length" :items="moreNav" :label="t('nav.more')" icon="pi pi-ellipsis-h" toggle-testid="more-menu" list-testid="more-list" />
      <NavDropdown v-if="adminNav.length" :items="adminNav" :label="t('nav.administration')" icon="pi pi-cog" toggle-testid="admin-menu" list-testid="admin-list" />
    </nav>
    <div class="end">
      <SelectButton v-model="current" :options="options" option-label="label" option-value="code" :allow-empty="false" :aria-label="t('shell.language')" data-testid="locale-switch" />
      <WorkerStatus />
      <HelpLink compact />
      <Button text size="small" icon="pi pi-palette" :aria-label="t('theme.title')" :title="t('theme.title')" data-testid="theme-button" @click="themePopover?.toggle($event)" />
      <Popover ref="themePopover"><div class="theme-pop"><ThemePicker /></div></Popover>
      <Button v-if="canSearch" text size="small" icon="pi pi-search" :label="t('wiki.quickFind.button')" :aria-keyshortcuts="'Control+K'" data-testid="quick-find" @click="paletteOpen = true" />
      <Button
        v-if="auth.me && !isSystemHost"
        text
        size="small"
        icon="pi pi-bookmark"
        :label="t('capture.button')"
        :aria-keyshortcuts="'Control+Shift+K'"
        data-testid="quick-capture"
        @click="captureOpen = true"
      />
      <template v-if="auth.me">
        <Select
          v-if="workspaces.length > 1"
          :model-value="workspaces.find((w) => w.isCurrent) ?? null"
          :options="workspaces"
          :option-label="workspaceName"
          :aria-label="t('nav.switchWorkspace')"
          size="small"
          data-testid="workspace-switcher"
          @update:model-value="switchWorkspace"
        />
        <NotificationBell v-if="!isSystemHost" />
        <RouterLink v-if="!isSystemHost" :to="{ name: 'profile' }" class="user" data-testid="user-name"><UserAvatar :user-id="auth.me.id" :name="auth.me.displayName" :size="28" /> <span class="user-name">{{ auth.me.displayName }}</span></RouterLink>
        <span v-else class="user" data-testid="user-name">{{ auth.me.displayName }}</span>
        <Button text size="small" icon="pi pi-sign-out" :label="t('nav.signOut')" data-testid="sign-out" @click="signOut" />
      </template>
    </div>
  </header>
  <CommandPalette v-if="canSearch" v-model:visible="paletteOpen" />
  <QuickCaptureDialog v-if="auth.me && !isSystemHost" v-model:visible="captureOpen" />
  <ShortcutsDialog v-model:visible="shortcutsOpen" />
  <BackToTop />
  <main id="main" class="shell-main" tabindex="-1">
    <Breadcrumbs v-if="auth.me" />
    <slot />
  </main>
</template>

<style scoped>
.shell-header {
  position: sticky;
  inset-block-start: 0;
  z-index: 10;
  display: flex;
  align-items: center;
  gap: var(--raavi-space-4);
  min-block-size: var(--raavi-header-height);
  padding-inline: var(--raavi-space-4);
  background: var(--raavi-surface);
  border-block-end: 1px solid var(--raavi-border);
  flex-wrap: wrap;
}
.brand { display: flex; align-items: center; gap: var(--raavi-space-2); font-weight: 700; min-inline-size: 0; }
.brand-name { overflow: hidden; text-overflow: ellipsis; white-space: nowrap; max-inline-size: min(12rem, 40vw); }
.brand-mark { flex: none; }
.nav { display: flex; gap: var(--raavi-space-1); flex-wrap: wrap; align-items: center; }
.menu-toggle { display: none; align-items: center; gap: var(--raavi-space-1); font: inherit; border: 1px solid var(--raavi-border); background: transparent; color: var(--raavi-text); padding: 0.3rem 0.7rem; border-radius: var(--raavi-radius-sm); cursor: pointer; }
/* Narrow screens: the navigation sits behind a "Menu" button as a column; the administration list opens inline instead of floating. */
@media (max-width: 960px) {
  .menu-toggle { display: inline-flex; }
  .nav { display: none; order: 9; flex-basis: 100%; flex-direction: column; align-items: stretch; padding-block: var(--raavi-space-2); border-block-start: 1px solid var(--raavi-border); }
  .nav.open { display: flex; }
  .nav .nav-link { padding: 0.55rem var(--raavi-space-3); }
}
.nav-link {
  display: inline-flex;
  align-items: center;
  gap: var(--raavi-space-1);
  padding: var(--raavi-space-1) var(--raavi-space-3);
  border-radius: var(--raavi-radius-sm);
  color: var(--raavi-text-muted);
  text-decoration: none;
}
.nav-link:hover, .nav-link.active { background: var(--p-primary-50, rgba(0, 0, 0, 0.04)); color: var(--p-primary-color); }
.end { display: flex; align-items: center; flex-wrap: wrap; gap: var(--raavi-space-2) var(--raavi-space-3); margin-inline-start: auto; min-inline-size: 0; }
.user { color: var(--raavi-text-muted); font-size: 0.9rem; display: inline-flex; align-items: center; gap: var(--raavi-space-2); text-decoration: none; }
.theme-pop { inline-size: min(22rem, 86vw); }
.shell-main { padding: var(--raavi-space-6) var(--raavi-space-4); outline: none; }
@media (max-width: 640px) {
  .user-name { display: none; }
  .brand-name { max-inline-size: min(9rem, 32vw); }
  /* Phones: hide button captions only when an icon is shown (avoids blank text-only controls). */
  .end :deep(.p-button:has(.p-button-icon) .p-button-label) { display: none; }
  .end :deep(.p-selectbutton) { flex-wrap: wrap; max-inline-size: 100%; }
  .shell-header { gap: var(--raavi-space-2); padding-inline: var(--raavi-space-2); }
  .shell-main { padding-inline: var(--raavi-space-2); }
}
</style>
