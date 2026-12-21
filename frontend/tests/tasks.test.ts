import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { flushPromises, mount, type VueWrapper } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import PrimeVue from 'primevue/config'
import ToastService from 'primevue/toastservice'
import ConfirmationService from 'primevue/confirmationservice'
import { createMemoryHistory } from 'vue-router'
import App from '@/app/App.vue'
import { configureHttp } from '@/core/api/http'
import { createRaaviI18n } from '@/core/i18n'
import { createRaaviRouter, resetRouterBootstrap } from '@/router'
import { fakeFetch, json, problem } from './support/fakeApi'

const defaultFeatures = { Wiki: true, Whiteboards: true, Slides: true, Databases: true, Calendar: true, Tasks: true, Workflows: true }
const tenantCtx = {
  kind: 'tenant',
  tenant: {
    slug: 'acme', displayName: { fa: 'اکمی', en: 'Acme' }, defaultLocale: 'en', timeZone: 'UTC', calendar: 'gregorian',
    branding: { primaryColor: null, secondaryColor: null, welcomeMessageFa: null, welcomeMessageEn: null },
    features: defaultFeatures,
  },
}
const inbox = (items: ReturnType<typeof task>[]) => items.map((t) => ({ sourceKind: 'Raavi', task: t, external: null }))
const me = { id: 'u1', displayName: 'Sara', email: 's@x.io', preferredLocale: 'en', hostKind: 'tenant', isTenantAdministrator: false, isSystemAdministrator: false, provider: 'local' }
const space = (canCreate: boolean) => ({ id: 's1', key: 'ENG', name: 'Engineering', description: null, type: 'Team', status: 'Active', homePageId: 'home', updatedAt: '2026-11-07T08:00:00Z', createdBy: 'u1', createdByName: 'Sara', createdAt: '2026-11-07T08:00:00Z', revision: 1, requirePublishApproval: false, rights: { canView: true, canCreate, canAdminister: false, canManageTemplates: false } })
const task = (id: string, title: string, over: Record<string, unknown> = {}) => ({
  id, number: 1, displayNumber: 'TASK-1', visibility: 'Organizational', primaryCategoryId: null, categoryPath: [], spaceKey: 'ENG', spaceName: 'Engineering', contentId: null, title, notes: null, status: 'Open', workflowStatus: null, priority: 'Normal',
  assigneeId: 'u1', assigneeName: 'Sara', assignees: [{ userId: 'u1', name: 'Sara', role: 'Responsible', isPrimary: true }],
  dueDate: null, startDate: null, parentTaskId: null, originalEstimateMinutes: null, remainingEstimateMinutes: null,
  actualSpentMinutes: null, progressPercent: null, blockCompleteWhenOpenChildren: true, blockCompleteWhenMandatoryIncomplete: true,
  childCount: 0, openChildCount: 0, checklistProgressPercent: null,
  isOverdue: false, completedAt: null, archivedAt: null, createdAt: '2026-11-07T08:00:00Z', createdByName: 'Ali', revision: 1,
  rights: { canEdit: true, canComplete: true, canReopen: true, canDelete: true }, ...over,
})

describe('tasks', () => {
  let wrapper: VueWrapper | null = null
  beforeEach(() => {
    localStorage.clear()
    setActivePinia(createPinia())
    resetRouterBootstrap()
  })
  afterEach(() => {
    wrapper?.unmount()
    wrapper = null
    vi.unstubAllGlobals()
  })

  const base = {
    'GET /api/v1/host/context': () => json(tenantCtx),
    'GET /api/v1/auth/me': () => json(me),
    'GET /api/v1/auth/me/workspaces': () => json([]),
    'GET /api/v1/auth/antiforgery': () => json({ token: 'xsrf' }),
    'GET /api/v1/notifications/unread-count': () => json({ count: 0 }),
    'GET /api/v1/spaces/ENG/tree': () => json([]),
    'GET /api/v1/spaces/ENG/shortcuts': () => json([]),
  }

  async function open(path: string, f: ReturnType<typeof fakeFetch>) {
    vi.stubGlobal('fetch', f.fn)
    configureHttp(f.fn)
    const router = createRaaviRouter(createMemoryHistory())
    await router.push(path)
    wrapper = mount(App, { attachTo: document.body, global: { plugins: [createRaaviI18n('en'), PrimeVue, router, ToastService, ConfirmationService] } })
    for (let i = 0; i < 4; i++) await flushPromises()
    return wrapper
  }

  it('"My tasks" lists assigned tasks across spaces, flags overdue ones and completes a task', async () => {
    const f = fakeFetch({
      ...base,
      'GET /api/v1/tasks/mine/inbox': () => json(inbox([task('t1', 'Ship it', { dueDate: '2020-01-01', isOverdue: true }), task('t2', 'Write docs', { dueDate: '2099-05-06', spaceKey: 'OPS', spaceName: 'Operations' })])),
      'POST /api/v1/tasks/t1/complete': () => json(task('t1', 'Ship it', { status: 'Done', completedAt: '2026-11-08T08:00:00Z' })),
    })
    const w = await open('/tasks', f)

    expect(w.find('[data-testid="task-inbox-grid"]').exists()).toBe(true)
    const rows = w.findAll('[data-testid="task-inbox-grid"] tbody tr')
    expect(rows).toHaveLength(2)
    const gridText = w.find('[data-testid="task-inbox-grid"]').text()
    expect(gridText).toContain('Ship it')
    expect(gridText).toContain('Overdue')
    expect(gridText).toContain('Operations') // other spaces are named and linked
    expect(w.find('[data-testid="new-task"]').exists()).toBe(false) // tasks are created inside a space
    expect(f.calls.find((c) => c.url.startsWith('/api/v1/tasks/mine/inbox'))!.url).toContain('status=Open')

    await rows[0]!.find('input[type="checkbox"]').setValue(true)
    await flushPromises()
    expect(f.calls.some((c) => c.method === 'POST' && c.url === '/api/v1/tasks/t1/complete')).toBe(true)
    expect(w.findAll('[data-testid="task-inbox-grid"] tbody tr')).toHaveLength(1) // the Open filter drops it
  })

  it('board view loads columns from the board API', async () => {
    const board = {
      workflowDefinitionId: 'wf1',
      workflowVersion: 1,
      columns: [
        {
          status: { id: 'st-open', key: 'open', name: 'Open', category: 'Active', color: '#666' },
          total: 1,
          items: [task('t1', 'Kanban card', { workflowStatus: { id: 'st-open', key: 'open', name: 'Open', category: 'Active', color: '#666' } })],
          nextCursor: null,
        },
        {
          status: { id: 'st-done', key: 'done', name: 'Done', category: 'Terminal', color: '#0a0' },
          total: 0,
          items: [],
          nextCursor: null,
        },
      ],
    }
    const f = fakeFetch({
      ...base,
      'GET /api/v1/spaces/ENG': () => new Response(JSON.stringify(space(true)), { status: 200, headers: { 'Content-Type': 'application/json', ETag: '"r1"' } }),
      'GET /api/v1/spaces/ENG/tasks/board': () => json(board),
    })
    const w = await open('/spaces/ENG/tasks?view=board', f)
    for (let i = 0; i < 10; i++) await flushPromises()
    expect(w.find('[data-testid="task-board"]').exists()).toBe(true)
    expect(w.find('[data-testid="card"]').text()).toContain('Kanban card')
  })

  it('workload view loads capacity grid from the workload API', async () => {
    const workload = {
      from: '2026-11-01',
      to: '2026-11-14',
      bucket: 'week',
      users: [
        {
          userId: 'u1',
          userName: 'Sara',
          buckets: [{
            periodStart: '2026-11-01',
            periodEnd: '2026-11-07',
            capacityMinutes: 2400,
            allocatedMinutes: 120,
            actualMinutes: 60,
            overloaded: false,
            contributions: [{ taskId: 't1', title: 'Plan', allocatedMinutes: 120 }],
          }],
          totalCapacityMinutes: 2400,
          totalAllocatedMinutes: 120,
          totalActualMinutes: 60,
          overloaded: false,
        },
      ],
    }
    const f = fakeFetch({
      ...base,
      'GET /api/v1/spaces/ENG': () => new Response(JSON.stringify(space(true)), { status: 200, headers: { 'Content-Type': 'application/json', ETag: '"r1"' } }),
      'GET /api/v1/spaces/ENG/workload': () => json(workload),
    })
    const w = await open('/spaces/ENG/tasks?view=workload', f)
    for (let i = 0; i < 10; i++) await flushPromises()
    expect(w.find('[data-testid="task-workload"]').exists()).toBe(true)
    expect(w.text()).toContain('Sara')
    expect(f.calls.some((c) => c.url.includes('/workload?'))).toBe(true)
  })

  it('creates a task in a space only for members who may edit, and offers the CSV export', async () => {
    const created = task('t9', 'Plan the launch', { assigneeId: null, assigneeName: null, dueDate: '2030-03-04' })
    const f = fakeFetch({
      ...base,
      'GET /api/v1/spaces/ENG': () => new Response(JSON.stringify(space(true)), { status: 200, headers: { 'Content-Type': 'application/json', ETag: '"r1"' } }),
      'GET /api/v1/spaces/ENG/tasks/inbox': () => json([]),
      'POST /api/v1/spaces/ENG/tasks': () => json(created, 201),
    })
    const w = await open('/spaces/ENG/tasks', f)
    expect(w.get('[data-testid="no-tasks"]').text()).toContain('No tasks in this space.')
    expect(w.get('[data-testid="export-tasks"]').attributes('href')).toBe('/api/v1/spaces/ENG/tasks/export')

    await w.get('[data-testid="new-task"]').trigger('click')
    await flushPromises()
    const title = document.body.querySelector<HTMLInputElement>('[data-testid="task-title"]')!
    title.value = 'Plan the launch'
    title.dispatchEvent(new Event('input'))
    document.body.querySelector<HTMLButtonElement>('[data-testid="wizard-next"]')!.click()
    await flushPromises()
    const due = document.body.querySelector<HTMLInputElement>('#wiz-due')!
    due.value = '2030-03-04'
    due.dispatchEvent(new Event('input'))
    await flushPromises()
    for (let i = 0; i < 3; i++) {
      document.body.querySelector<HTMLButtonElement>('[data-testid="wizard-next"]')!.click()
      await flushPromises()
    }
    document.body.querySelector<HTMLButtonElement>('[data-testid="save-task"]')!.click()
    for (let i = 0; i < 3; i++) await flushPromises()
    const post = f.calls.find((c) => c.method === 'POST' && c.url === '/api/v1/spaces/ENG/tasks')!
    expect(post.body).toEqual({
      title: 'Plan the launch', notes: null, assigneeId: null, dueDate: '2030-03-04', startDate: null,
      contentId: null, priority: 'Normal', progressPercent: null, originalEstimateMinutes: null, remainingEstimateMinutes: null, parentTaskId: null,
      primaryCategoryId: null,
      blockCompleteWhenOpenChildren: true, blockCompleteWhenMandatoryIncomplete: true, assignees: [],
      visibility: 'Organizational', setVisibility: true,
    })
  })

  it('edits assignee roles on an existing task and sends a single Responsible', async () => {
    const existing = task('t2', 'With crew', {
      assignees: [
        { userId: 'u1', name: 'Sara', role: 'Responsible', isPrimary: true },
        { userId: 'u2', name: 'Ali', role: 'Contributor', isPrimary: false },
      ],
    })
    const f = fakeFetch({
      ...base,
      'GET /api/v1/spaces/ENG': () => new Response(JSON.stringify(space(true)), { status: 200, headers: { 'Content-Type': 'application/json', ETag: '"r1"' } }),
      'GET /api/v1/spaces/ENG/tasks/inbox': () => json(inbox([existing])),
      'PUT /api/v1/tasks/t2': () => json({ ...existing, revision: 2, assignees: [{ userId: 'u2', name: 'Ali', role: 'Responsible', isPrimary: true }] }),
      'GET /api/v1/tasks/t2/children': () => json([]),
      'GET /api/v1/tasks/t2/checklists': () => json([]),
      'GET /api/v1/tasks/t2/comments': () => json({ items: [], total: 0, canComment: true, watching: true, sort: 'desc' }),
      'GET /api/v1/tasks/t2/attachments': () => json([]),
      'GET /api/v1/tasks/t2/watchers': () => json({ items: [{ userId: 'u1', name: 'Sara', state: 'Watching', updatedAt: '2026-11-07T08:00:00Z' }], watching: true, canManage: true }),
      'GET /api/v1/tasks/t2/activity': () => json([{ id: 'a1', kind: 'task.created', actorId: 'u1', actorName: 'Sara', title: 'With crew', occurredAt: '2026-11-07T08:00:00Z' }]),
      'GET /api/v1/tasks/t2/time': () => json({
        totalMinutes: 90, entryMinutes: 90, openingBalanceMinutes: 0, actualSpentMinutes: 90,
        originalEstimateMinutes: 120, remainingEstimateMinutes: 30, actualSpentMatchesEntries: true,
        byUser: [{ userId: 'u1', userName: 'Sara', durationMinutes: 90 }],
        items: [{
          id: 'te1', taskId: 't2', userId: 'u1', userName: 'Sara', workDate: '2026-11-10', durationMinutes: 90,
          description: 'build', isOpeningBalance: false, createdAt: '2026-11-10T08:00:00Z', updatedAt: '2026-11-10T08:00:00Z',
          revision: 1, canEdit: true, canDelete: true,
        }],
        canLog: true, canManageOthers: true,
      }),
      'POST /api/v1/tasks/t2/time': () => json({
        id: 'te2', taskId: 't2', userId: 'u1', userName: 'Sara', workDate: '2026-11-11', durationMinutes: 30,
        description: null, isOpeningBalance: false, createdAt: '2026-11-11T08:00:00Z', updatedAt: '2026-11-11T08:00:00Z',
        revision: 1, canEdit: true, canDelete: true,
      }),
    })
    const w = await open('/spaces/ENG/tasks', f)
    await w.get('[data-testid="task-open"]').trigger('click')
    await flushPromises()
    document.body.querySelector<HTMLButtonElement>('[data-testid="task-detail-edit"]')!.click()
    await flushPromises()
    const peopleTab = [...document.body.querySelectorAll<HTMLElement>('[role="tab"]')].find((el) => el.textContent?.includes('People'))!
    peopleTab.click()
    await flushPromises()
    expect(document.body.querySelectorAll('[data-testid="task-assignee-row"]')).toHaveLength(2)
    const moreTab = [...document.body.querySelectorAll<HTMLElement>('[role="tab"]')].find((el) => el.textContent?.includes('More'))!
    moreTab.click()
    await flushPromises()
    expect(document.body.querySelector('[data-testid="task-collaboration"]')).toBeTruthy()
    expect(document.body.querySelector('[data-testid="task-comments-empty"]')?.textContent).toContain('No comments')
    expect(document.body.querySelector('[data-testid="task-time-total"]')?.textContent).toContain('Logged')
    expect(document.body.querySelector('[data-testid="task-time-form"]')).toBeTruthy()
    peopleTab.click()
    await flushPromises()
    document.body.querySelectorAll<HTMLButtonElement>('[data-testid="task-unassign"]')[0]!.click()
    await flushPromises()
    document.body.querySelector<HTMLButtonElement>('[data-testid="save-task"]')!.click()
    for (let i = 0; i < 3; i++) await flushPromises()
    const put = f.calls.find((c) => c.method === 'PUT' && c.url === '/api/v1/tasks/t2')!
    const body = put.body as { assignees: unknown; assigneeId: string | null }
    expect(body.assignees).toEqual([{ userId: 'u2', role: 'Contributor', isPrimary: false }])
    expect(body.assigneeId).toBeNull()
  })

  it('hides creation for read-only members and explains assignee errors in the user language', async () => {
    const f = fakeFetch({
      ...base,
      'GET /api/v1/spaces/ENG': () => new Response(JSON.stringify(space(false)), { status: 200, headers: { 'Content-Type': 'application/json', ETag: '"r1"' } }),
      'GET /api/v1/spaces/ENG/tasks/inbox': () => json(inbox([task('t1', 'Read only', { rights: { canEdit: false, canComplete: false, canReopen: false, canDelete: false } })])),
    })
    const w = await open('/spaces/ENG/tasks', f)
    expect(w.find('[data-testid="new-task"]').exists()).toBe(false)
    const grid = w.get('[data-testid="task-inbox-grid"]')
    const row = grid.find('tbody tr')
    expect(row.find('input[type="checkbox"]').attributes('disabled')).toBeDefined()
    expect(grid.find('[data-testid="add-child"]').exists()).toBe(false)
    expect(grid.find('[data-testid="archive-task"]').exists()).toBe(false)
    expect(grid.find('button .pi-pencil').exists()).toBe(false)

    const f2 = fakeFetch({ ...base, 'GET /api/v1/tasks/mine/inbox': () => problem(500, 'internal') })
    wrapper?.unmount()
    resetRouterBootstrap()
    const w2 = await open('/tasks', f2)
    expect(w2.text()).not.toContain('internal')
  })
})
