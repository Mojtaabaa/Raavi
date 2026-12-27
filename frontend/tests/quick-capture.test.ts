import { afterEach, describe, expect, it, vi } from 'vitest'
import { flushPromises, mount } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import PrimeVue from 'primevue/config'
import ToastService from 'primevue/toastservice'
import { createMemoryHistory, createRouter } from 'vue-router'
import QuickCaptureDialog from '@/modules/capture/QuickCaptureDialog.vue'
import { createRaaviI18n } from '@/core/i18n'
import { configureHttp } from '@/core/api/http'
import { fakeFetch, json } from './support/fakeApi'
import { useAuthStore } from '@/stores/auth'
import { useHostStore } from '@/stores/host'
import { useFeatureStore } from '@/stores/features'

const { addCaptureRemote } = vi.hoisted(() => ({
  addCaptureRemote: vi.fn(async () => ({ merged: false })),
}))

vi.mock('@/modules/capture/captureSync', () => ({ addCaptureRemote }))

describe('quick capture dialog', () => {
  afterEach(() => {
    document.body.innerHTML = ''
    vi.unstubAllGlobals()
    addCaptureRemote.mockClear()
  })

  it('shows space picker for links and saves with success path', async () => {
    setActivePinia(createPinia())
    const f = fakeFetch({
      'GET /api/v1/spaces': () => json([{ key: 'OPS', name: 'Ops' }]),
    })
    configureHttp(f.fn)
    vi.stubGlobal('fetch', f.fn)

    const router = createRouter({
      history: createMemoryHistory(),
      routes: [{ path: '/', name: 'home', component: { template: '<div/>' } }],
    })

    const pinia = createPinia()
    setActivePinia(pinia)
    const auth = useAuthStore()
    auth.me = { id: 'u1', displayName: 'Test', email: 't@example.com' } as typeof auth.me
    useHostStore().context = {
      kind: 'tenant',
      tenant: { slug: 'acme', features: { Wiki: true, Tasks: true } },
    } as never
    expect(useFeatureStore().on('Wiki')).toBe(true)

    const w = mount(QuickCaptureDialog, {
      attachTo: document.body,
      props: { visible: true },
      global: { plugins: [pinia, createRaaviI18n('en'), PrimeVue, ToastService, router] },
    })
    await flushPromises()
    await new Promise((r) => setTimeout(r, 60))

    const linkBtn = document.body.querySelector('[aria-labelledby="cap-kind"] button:nth-of-type(2)') as HTMLButtonElement
    linkBtn?.click()
    await flushPromises()
    expect(document.body.querySelector('[data-testid="capture-space"]')).toBeTruthy()

    const body = document.body.querySelector<HTMLTextAreaElement>('[data-testid="capture-body"]')!
    body.value = 'https://example.com/article'
    body.dispatchEvent(new Event('input'))
    await flushPromises()
    document.body.querySelector<HTMLButtonElement>('[data-testid="capture-save"]')!.click()
    await flushPromises()

    expect(addCaptureRemote).toHaveBeenCalledWith(
      'acme',
      'u1',
      expect.objectContaining({ kind: 'link', body: 'https://example.com/article' }),
    )
    w.unmount()
  })
})