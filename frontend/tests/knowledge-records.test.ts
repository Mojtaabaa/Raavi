import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { flushPromises, mount, type VueWrapper } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import PrimeVue from 'primevue/config'
import ToastService from 'primevue/toastservice'
import { createMemoryHistory, createRouter } from 'vue-router'
import KnowledgeRecordsHubView from '@/modules/wiki/views/KnowledgeRecordsHubView.vue'
import { createRaaviI18n } from '@/core/i18n'
import { configureHttp } from '@/core/api/http'
import { fakeFetch, json } from './support/fakeApi'

describe('knowledge records hub', () => {
  let wrapper: VueWrapper | null = null

  beforeEach(() => setActivePinia(createPinia()))
  afterEach(() => {
    wrapper?.unmount()
    document.body.innerHTML = ''
    vi.unstubAllGlobals()
  })

  it('lists decision records and opens create with system template', async () => {
    const f = fakeFetch({
      'GET /api/v1/spaces': () => json([{ key: 'ENG', name: 'Engineering' }]),
      'GET /api/v1/knowledge-records': () =>
        json([
          {
            id: 'd1',
            title: 'ADR-001 Cache',
            spaceKey: 'ENG',
            spaceName: 'Engineering',
            slug: 'adr-001',
            lifecycleStatus: 'Draft',
            updatedAt: '2026-12-05T12:00:00Z',
          },
        ]),
    })
    configureHttp(f.fn)
    vi.stubGlobal('fetch', f.fn)

    const router = createRouter({
      history: createMemoryHistory(),
      routes: [
        { path: '/decisions', name: 'decisions-hub', component: KnowledgeRecordsHubView, props: { recordKind: 'Decision' } },
        { path: '/incidents', name: 'incidents-hub', component: KnowledgeRecordsHubView, props: { recordKind: 'Incident' } },
        { path: '/systems', name: 'systems-hub', component: KnowledgeRecordsHubView, props: { recordKind: 'System' } },
        { path: '/spaces/:key/pages/new', name: 'page-create', component: { template: '<div/>' } },
      ],
    })
    await router.push('/decisions')

    wrapper = mount(KnowledgeRecordsHubView, {
      attachTo: document.body,
      props: { recordKind: 'Decision' },
      global: { plugins: [createRaaviI18n('en'), PrimeVue, ToastService, router] },
    })
    await flushPromises()
    await new Promise((r) => setTimeout(r, 80))
    await flushPromises()

    expect(wrapper.find('[data-testid="records-hub-Decision"]').exists()).toBe(true)
    expect(document.body.textContent).toContain('ADR-001 Cache')

    await wrapper.get('[data-testid="records-create"]').trigger('click')
    await flushPromises()
    await new Promise((r) => setTimeout(r, 40))
    const createBtn = document.body.querySelectorAll('.p-dialog-footer button').item(1) as HTMLButtonElement
    createBtn?.click()
    await flushPromises()

    expect(router.currentRoute.value.name).toBe('page-create')
    expect(router.currentRoute.value.query.systemTemplate).toBe('decision-record')
  })
})