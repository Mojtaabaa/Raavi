import { createRouter, createWebHistory, type RouteLocationNormalized, type RouteRecordRaw } from 'vue-router'
import { setDisplay } from '@/core/runtime/display'
import { routerBase } from '@/core/runtime/base'
import { useHostStore } from '@/stores/host'
import { useAuthStore } from '@/stores/auth'
import { useLocaleStore } from '@/stores/locale'
import { applyBranding } from '@/core/theme/branding'
import { useFeatureStore } from '@/stores/features'

declare module 'vue-router' {
  interface RouteMeta {
    /** Route exists only on this host kind (mirrors the backend's host-kind enforcement). */
    host?: 'tenant' | 'system'
    requires?: 'user' | 'tenantAdmin' | 'systemAdmin'
    /** Signed-in users are sent home. */
    guestOnly?: boolean
    /** Rendered without the application shell. */
    bare?: boolean
    /** Reachable by anyone on any host, also when the API is down (the status page). */
    public?: boolean
    /** Requires an effective workspace feature from host context. */
    feature?: 'Wiki' | 'Whiteboards' | 'Slides' | 'Databases' | 'Calendar' | 'Tasks' | 'Workflows'
  }
}

export const routes: RouteRecordRaw[] = [
  { path: '/', name: 'home', component: () => import('@/modules/wiki/views/HomeView.vue'), meta: { host: 'tenant', requires: 'user', feature: 'Wiki' } },
  { path: '/databases/:id', name: 'database', component: () => import('@/modules/databases/DatabaseView.vue'), meta: { host: 'tenant', requires: 'user', feature: 'Databases' } },
  { path: '/whiteboards/:id', name: 'whiteboard', component: () => import('@/modules/whiteboards/WhiteboardView.vue'), meta: { host: 'tenant', requires: 'user', feature: 'Whiteboards' } },
  { path: '/slides/:id', name: 'slide-deck', component: () => import('@/modules/slides/SlideDeckView.vue'), meta: { host: 'tenant', requires: 'user', feature: 'Slides' } },
  { path: '/slides/:id/print', name: 'slide-print', component: () => import('@/modules/slides/SlidesPrintView.vue'), meta: { host: 'tenant', requires: 'user', feature: 'Slides', bare: true } },
  { path: '/inbox', name: 'inbox', component: () => import('@/modules/inbox/UnifiedInboxView.vue'), meta: { host: 'tenant', requires: 'user' } },
  {
    path: '/knowledge-queue',
    name: 'knowledge-queue',
    component: () => import('@/modules/capture/KnowledgeQueueView.vue'),
    meta: { host: 'tenant', requires: 'user', feature: 'Wiki' },
  },
  {
    path: '/decisions',
    name: 'decisions-hub',
    component: () => import('@/modules/wiki/views/KnowledgeRecordsHubView.vue'),
    props: { recordKind: 'Decision' },
    meta: { host: 'tenant', requires: 'user', feature: 'Wiki' },
  },
  {
    path: '/incidents',
    name: 'incidents-hub',
    component: () => import('@/modules/wiki/views/KnowledgeRecordsHubView.vue'),
    props: { recordKind: 'Incident' },
    meta: { host: 'tenant', requires: 'user', feature: 'Wiki' },
  },
  {
    path: '/systems',
    name: 'systems-hub',
    component: () => import('@/modules/wiki/views/KnowledgeRecordsHubView.vue'),
    props: { recordKind: 'System' },
    meta: { host: 'tenant', requires: 'user', feature: 'Wiki' },
  },
  { path: '/approvals', name: 'approvals', component: () => import('@/modules/approvals/ApprovalsView.vue'), meta: { host: 'tenant', requires: 'user' } },
  { path: '/calendar', name: 'calendar', component: () => import('@/modules/calendar/CalendarView.vue'), meta: { host: 'tenant', requires: 'user', feature: 'Calendar' } },
  { path: '/tasks', name: 'tasks', component: () => import('@/modules/tasks/TasksView.vue'), meta: { host: 'tenant', requires: 'user', feature: 'Tasks' } },
  { path: '/prompts', name: 'prompts', component: () => import('@/modules/prompts/PromptHubView.vue'), meta: { host: 'tenant', requires: 'user' } },
  { path: '/prompts/new', name: 'prompt-new', component: () => import('@/modules/prompts/PromptEditView.vue'), meta: { host: 'tenant', requires: 'user' } },
  { path: '/prompts/:id', name: 'prompt', component: () => import('@/modules/prompts/PromptEditView.vue'), meta: { host: 'tenant', requires: 'user' } },
  { path: '/spaces', name: 'spaces', component: () => import('@/modules/wiki/views/SpacesView.vue'), meta: { host: 'tenant', requires: 'user', feature: 'Wiki' } },
  {
    path: '/spaces/:key',
    component: () => import('@/modules/wiki/views/SpaceLayout.vue'),
    meta: { host: 'tenant', requires: 'user', feature: 'Wiki' },
    children: [
      { path: '', name: 'space', component: () => import('@/modules/wiki/views/SpaceOverview.vue') },
      { path: 'workflows', name: 'space-workflows', component: () => import('@/modules/workflows/WorkflowsView.vue'), meta: { feature: 'Workflows' } },
      { path: 'whiteboards', name: 'space-whiteboards', component: () => import('@/modules/whiteboards/WhiteboardsView.vue'), meta: { feature: 'Whiteboards' } },
      { path: 'slides', name: 'space-slides', component: () => import('@/modules/slides/SlidesView.vue'), meta: { feature: 'Slides' } },
      { path: 'databases', name: 'space-databases', component: () => import('@/modules/databases/DatabasesView.vue'), meta: { feature: 'Databases' } },
      { path: 'calendar', name: 'space-calendar', component: () => import('@/modules/calendar/CalendarView.vue'), meta: { feature: 'Calendar' } },
      { path: 'tasks', name: 'space-tasks', component: () => import('@/modules/tasks/TasksView.vue'), meta: { feature: 'Tasks' } },
      { path: 'blog', name: 'space-blog', component: () => import('@/modules/wiki/views/BlogListView.vue') },
      { path: 'blog/:id', name: 'blog-post', component: () => import('@/modules/wiki/views/BlogPostView.vue') },
      { path: 'request', name: 'space-page-request', component: () => import('@/modules/wiki/views/PageRequestFormView.vue') },
      { path: 'analytics', name: 'space-analytics', component: () => import('@/modules/wiki/views/SpaceAnalyticsView.vue') },
      { path: 'settings', name: 'space-settings', component: () => import('@/modules/wiki/views/SpaceSettingsView.vue') },
      { path: 'create', name: 'page-create', component: () => import('@/modules/wiki/views/PageEditView.vue') },
      { path: 'pages/:id/edit', name: 'page-edit', component: () => import('@/modules/wiki/views/PageEditView.vue') },
      { path: 'pages/:id/history', name: 'page-history', component: () => import('@/modules/wiki/views/HistoryView.vue') },
      { path: 'pages/:id/graph', name: 'page-graph', component: () => import('@/modules/wiki/views/KnowledgeGraphView.vue') },
      { path: 'pages/:id/:slug?', name: 'page', component: () => import('@/modules/wiki/views/PageView.vue') },
    ],
  },
  { path: '/labels/:name', name: 'label', component: () => import('@/modules/wiki/views/LabelView.vue'), meta: { host: 'tenant', requires: 'user', feature: 'Wiki' } },
  { path: '/search', name: 'search', component: () => import('@/modules/ai/SmartSearchView.vue'), meta: { host: 'tenant', requires: 'user' } },
  { path: '/wiki/search', name: 'wiki-search', component: () => import('@/modules/wiki/views/SearchView.vue'), meta: { host: 'tenant', requires: 'user', feature: 'Wiki' } },
  { path: '/admin/activity', name: 'admin-activity', component: () => import('@/modules/administration/views/ActivityLogView.vue'), meta: { host: 'tenant', requires: 'tenantAdmin' } },
  { path: '/admin/labels', name: 'admin-labels', component: () => import('@/modules/administration/views/LabelsAdminView.vue'), meta: { host: 'tenant', requires: 'tenantAdmin' } },
  { path: '/admin/task-categories', name: 'admin-task-categories', component: () => import('@/modules/administration/views/TaskCategoriesAdminView.vue'), meta: { host: 'tenant', requires: 'tenantAdmin', feature: 'Tasks' } },
  { path: '/admin/task-security', name: 'admin-task-security', component: () => import('@/modules/administration/views/TaskSecurityAdminView.vue'), meta: { host: 'tenant', requires: 'tenantAdmin', feature: 'Tasks' } },
  { path: '/admin/knowledge-maintenance', name: 'admin-knowledge-maintenance', component: () => import('@/modules/administration/views/KnowledgeMaintenanceView.vue'), meta: { host: 'tenant', requires: 'tenantAdmin', feature: 'Wiki' } },
  { path: '/admin/mcp', name: 'admin-mcp', component: () => import('@/modules/administration/views/McpAdminView.vue'), meta: { host: 'tenant', requires: 'tenantAdmin' } },
  { path: '/admin/permissions', name: 'admin-permissions', component: () => import('@/modules/wiki/views/GlobalPermissionsView.vue'), meta: { host: 'tenant', requires: 'tenantAdmin' } },
  { path: '/login', name: 'login', component: () => import('@/modules/identity/views/LoginView.vue'), meta: { host: 'tenant', guestOnly: true } },
  { path: '/invitations/accept', name: 'accept-invitation', component: () => import('@/modules/identity/views/AcceptInvitationView.vue'), meta: { host: 'tenant' } },
  { path: '/admin/members', name: 'admin-members', component: () => import('@/modules/identity/views/MembersView.vue'), meta: { host: 'tenant', requires: 'tenantAdmin' } },
  { path: '/me', name: 'profile', component: () => import('@/modules/identity/views/ProfileView.vue'), meta: { host: 'tenant', requires: 'user' } },
  {
    path: '/me/favorites',
    name: 'favorites',
    component: () => import('@/modules/wiki/views/FavoritesView.vue'),
    meta: { host: 'tenant', requires: 'user', feature: 'Wiki' },
  },
  {
    path: '/me/collections',
    name: 'collections',
    component: () => import('@/modules/wiki/views/CollectionsView.vue'),
    meta: { host: 'tenant', requires: 'user', feature: 'Wiki' },
  },
  { path: '/me/agent-approvals', name: 'agent-approvals', component: () => import('@/modules/identity/views/AgentApprovalsView.vue'), meta: { host: 'tenant', requires: 'user' } },
  { path: '/admin/export', name: 'admin-export', component: () => import('@/modules/administration/views/ExportView.vue'), meta: { host: 'tenant', requires: 'tenantAdmin' } },
  { path: '/admin/integrations', name: 'admin-integrations', component: () => import('@/modules/integrations/IntegrationsHubView.vue'), meta: { host: 'tenant', requires: 'tenantAdmin' } },
  { path: '/admin/connectors', name: 'admin-connectors', component: () => import('@/modules/integrations/ConnectorsView.vue'), meta: { host: 'tenant', requires: 'tenantAdmin' } },
  { path: '/admin/messaging', name: 'admin-messaging', component: () => import('@/modules/integrations/MessagingConnectorsView.vue'), meta: { host: 'tenant', requires: 'tenantAdmin' } },
  { path: '/admin/webhooks', name: 'admin-webhooks', component: () => import('@/modules/integrations/WebhooksView.vue'), meta: { host: 'tenant', requires: 'tenantAdmin' } },
  { path: '/admin/branding', name: 'admin-branding', component: () => import('@/modules/administration/views/BrandingSettingsView.vue'), meta: { host: 'tenant', requires: 'tenantAdmin' } },
  { path: '/admin/display', name: 'admin-display', component: () => import('@/modules/administration/views/DisplaySettingsView.vue'), meta: { host: 'tenant', requires: 'tenantAdmin' } },
  { path: '/admin/presentation', name: 'admin-presentation', component: () => import('@/modules/administration/views/PresentationSettingsView.vue'), meta: { host: 'tenant', requires: 'tenantAdmin' } },
  { path: '/admin/features', name: 'admin-features', component: () => import('@/modules/administration/views/FeatureSettingsView.vue'), meta: { host: 'tenant', requires: 'tenantAdmin' } },
  { path: '/admin/ai', name: 'admin-ai', component: () => import('@/modules/ai/AiSettingsView.vue'), meta: { host: 'tenant', requires: 'tenantAdmin' } },
  { path: '/admin/providers', name: 'admin-providers', component: () => import('@/modules/identity/views/ProvidersView.vue'), meta: { host: 'tenant', requires: 'tenantAdmin' } },
  { path: '/admin/migrations/confluence', name: 'admin-migrations', component: () => import('@/modules/administration/views/ConfluenceMigrationView.vue'), meta: { host: 'tenant', requires: 'tenantAdmin' } },
  { path: '/admin/path-rewrites', name: 'admin-path-rewrites', component: () => import('@/modules/administration/views/PathLinkRewritesView.vue'), meta: { host: 'tenant', requires: 'tenantAdmin' } },
  { path: '/admin/handoff-providers', name: 'admin-handoff-providers', component: () => import('@/modules/administration/views/HandoffProvidersView.vue'), meta: { host: 'tenant', requires: 'tenantAdmin' } },
  { path: '/admin/groups', name: 'admin-groups', component: () => import('@/modules/identity/views/GroupsView.vue'), meta: { host: 'tenant', requires: 'tenantAdmin' } },
  { path: '/system', name: 'system-home', component: () => import('@/modules/tenants/views/DiscoveryView.vue'), meta: { host: 'system' } },
  { path: '/system/login', name: 'system-login', component: () => import('@/modules/identity/views/SystemLoginView.vue'), meta: { host: 'system', guestOnly: true } },
  { path: '/system/setup', name: 'system-setup', component: () => import('@/modules/identity/views/SystemSetupView.vue'), meta: { host: 'system' } },
  { path: '/system/errors', name: 'system-errors', component: () => import('@/modules/administration/views/ErrorLogView.vue'), meta: { host: 'system', requires: 'systemAdmin' } },
  { path: '/system/email', name: 'system-email', component: () => import('@/modules/tenants/views/SystemEmailView.vue'), meta: { host: 'system', requires: 'systemAdmin' } },
  { path: '/system/users', name: 'system-users', component: () => import('@/modules/tenants/views/SystemUsersView.vue'), meta: { host: 'system', requires: 'systemAdmin' } },
  { path: '/system/tenants', name: 'system-tenants', component: () => import('@/modules/tenants/views/SystemTenantsView.vue'), meta: { host: 'system', requires: 'systemAdmin' } },
  {
    path: '/docs',
    component: () => import('@/modules/public-docs/PublicDocsLayout.vue'),
    meta: { host: 'tenant', bare: true, public: true },
    children: [
      { path: '', name: 'public-docs-home', component: () => import('@/modules/public-docs/PublicDocsHomeView.vue') },
      { path: ':spaceKey', name: 'public-docs-space', component: () => import('@/modules/public-docs/PublicDocsSpaceView.vue') },
      { path: ':spaceKey/:slug', name: 'public-docs-page', component: () => import('@/modules/public-docs/PublicDocsPageView.vue') },
    ],
  },
  {
    path: '/p/:spaceKey/:slug',
    redirect: (to) => ({
      name: 'public-docs-page',
      params: { spaceKey: String(to.params.spaceKey), slug: String(to.params.slug) },
    }),
    meta: { host: 'tenant', public: true },
  },
  { path: '/share/:token', name: 'share-page', component: () => import('@/modules/wiki/views/SharePageView.vue'), meta: { host: 'tenant', bare: true, public: true } },
  { path: '/status', name: 'status', component: () => import('@/modules/status/StatusView.vue'), meta: { bare: true, public: true } },
  { path: '/not-found', name: 'not-found', component: () => import('@/modules/tenants/views/WorkspaceNotFound.vue'), meta: { bare: true } },
  { path: '/:pathMatch(.*)*', name: 'not-found-page', component: () => import('@/modules/tenants/views/NotFoundPage.vue') },
]

let bootstrapped = false

/** Loads host context and session once, then applies tenant branding and locale precedence (user → tenant → system). */
async function bootstrap(): Promise<void> {
  if (bootstrapped) return
  const host = useHostStore()
  const auth = useAuthStore()
  const locale = useLocaleStore()
  const ctx = await host.load()
  if (ctx.kind === 'tenant') {
    applyBranding(ctx.tenant.branding)
    locale.applyTenantDefault(ctx.tenant.defaultLocale)
    setDisplay(ctx.tenant.timeZone, ctx.tenant.calendar)
  }
  if (ctx.kind === 'tenant' || ctx.kind === 'system') {
    const me = await auth.load()
    if (me?.preferredLocale) locale.applyUserPreference(me.preferredLocale)
    if (me?.id && ctx.kind === 'tenant') {
      const { ensureGuestHighlightsMerged } = await import('@/modules/wiki/pageHighlightGuestMerge')
      void ensureGuestHighlightsMerged(ctx.tenant.slug, me.id)
    }
  }
  bootstrapped = true
}

/** Exported for tests. */
export async function guard(to: RouteLocationNormalized) {
  await bootstrap()
  const host = useHostStore()
  const auth = useAuthStore()
  const kind = host.context?.kind

  if (to.meta.public) return true
  // The API did not answer the very first request: explain why instead of looping between routes that all need it.
  if (kind === 'unavailable') return { name: 'status' }
  if (kind === 'not-found') return to.name === 'not-found' ? true : { name: 'not-found' }
  if (to.name === 'not-found') return true

  const homeFor = kind === 'system' ? { name: 'system-home' } : { name: 'home' }
  if (to.meta.host && to.meta.host !== kind) return homeFor

  const me = auth.me
  if (to.meta.guestOnly && me) return kind === 'system' ? (me.isSystemAdministrator ? { name: 'system-tenants' } : homeFor) : homeFor

  const loginFor = kind === 'system' ? 'system-login' : 'login'
  if (to.meta.requires && !me) return { name: loginFor, query: { redirect: to.fullPath } }
  if (to.meta.requires === 'tenantAdmin' && !me?.isTenantAdministrator) return homeFor
  if (to.meta.requires === 'systemAdmin' && !me?.isSystemAdministrator) return { name: 'system-login' }

  const featureKey = [...to.matched].reverse().find((r) => r.meta.feature)?.meta.feature
  if (featureKey) {
    const features = useFeatureStore()
    if (!features.on(featureKey)) {
      if (features.on('Wiki')) return { name: 'home' }
      if (features.on('Tasks')) return { name: 'tasks' }
      if (features.on('Calendar')) return { name: 'calendar' }
      return { name: 'profile' }
    }
  }

  return true
}

export function createRaaviRouter(history = createWebHistory(routerBase())) {
  const router = createRouter({ history, routes })
  router.beforeEach(guard)
  return router
}

/** For tests: forget bootstrap state. */
export function resetRouterBootstrap(): void {
  bootstrapped = false
}

/** Only same-app relative paths are accepted as post-login redirects (open-redirect protection). */
export function safeRedirect(value: unknown): string | null {
  return typeof value === 'string' && value.startsWith('/') && !value.startsWith('//') && !value.includes('\\') ? value : null
}
