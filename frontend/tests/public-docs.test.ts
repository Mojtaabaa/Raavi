import { beforeEach, describe, expect, it, vi } from 'vitest'
import { mount, flushPromises } from '@vue/test-utils'
import { createMemoryHistory } from 'vue-router'
import { createPinia, setActivePinia } from 'pinia'
import PrimeVue from 'primevue/config'
import ToastService from 'primevue/toastservice'
import ConfirmationService from 'primevue/confirmationservice'
import App from '@/app/App.vue'
import AppShell from '@/layouts/AppShell.vue'
import { createRaaviI18n } from '@/core/i18n'
import { createRaaviRouter, resetRouterBootstrap } from '@/router'
import PublicDocsLayout from '@/modules/public-docs/PublicDocsLayout.vue'
import { extractHeadings } from '@/modules/public-docs/extractHeadings'
import { configureHttp } from '@/core/api/http'

describe('public documentation UI', () => {
  beforeEach(() => {
    localStorage.clear()
    setActivePinia(createPinia())
    resetRouterBootstrap()
    configureHttp(async (url, init) => {
      const path = String(url)
      if (path.includes('/host/context')) {
        return new Response(
          JSON.stringify({
            kind: 'tenant',
            tenant: { code: 'T1', slug: 't1', displayNameFa: 'آ', displayNameEn: 'T', defaultLocale: 'fa', branding: null },
          }),
          { status: 200, headers: { 'Content-Type': 'application/json' } },
        )
      }
      if (path.includes('/public/docs/spaces') && !path.includes('/pages/')) {
        if (path.endsWith('/spaces') || path.endsWith('/spaces/')) {
          return new Response(JSON.stringify([{ key: 'DOC', name: 'Manual', description: null }]), {
            status: 200,
            headers: { 'Content-Type': 'application/json' },
          })
        }
        if (path.includes('/navigation')) {
          return new Response(JSON.stringify([{ title: 'Intro', slug: 'intro', children: [] }]), {
            status: 200,
            headers: { 'Content-Type': 'application/json' },
          })
        }
        return new Response(
          JSON.stringify({
            spaceKey: 'DOC',
            title: 'Manual',
            description: null,
            defaultLocale: 'fa',
            showSearch: true,
            showToc: true,
            showBreadcrumbs: true,
            showLastUpdated: true,
            portalRevision: 1,
            homePageContentId: null,
          }),
          { status: 200, headers: { 'Content-Type': 'application/json' } },
        )
      }
      if (path.includes('/pages/intro')) {
        return new Response(
          JSON.stringify({
            title: 'Intro',
            slug: 'intro',
            body: {
              schema: 'raavi.doc',
              schemaVersion: 1,
              doc: {
                type: 'doc',
                content: [
                  { type: 'heading', attrs: { level: 2 }, content: [{ type: 'text', text: 'Hello' }] },
                  { type: 'paragraph', content: [{ type: 'text', text: 'World' }] },
                ],
              },
            },
            versionId: '11111111-1111-1111-1111-111111111111',
            versionNumber: 1,
            updatedAt: '2026-01-01T00:00:00Z',
            breadcrumbs: [],
            meta: { description: null, allowSearchIndexing: true },
            seo: {
              seoTitle: 'Intro',
              description: 'Intro desc',
              suggestedDescription: null,
              canonicalPath: '/docs/DOC/intro',
              canonicalUrlOverride: null,
              ogImageUrl: null,
              ogImageAttachmentPath: null,
              allowSearchIndexing: true,
              noArchive: false,
              siteName: 'Manual',
              locale: 'fa',
              dateModified: '2026-01-01T00:00:00Z',
              breadcrumbsJsonLd: [],
            },
            portalRevision: 1,
            settingsRevision: 1,
            attachmentTokens: {},
            isPreview: false,
          }),
          { status: 200,
            headers: { 'Content-Type': 'application/json' } },
        )
      }
      if (path.includes('/auth/antiforgery')) {
        return new Response(JSON.stringify({ token: 't' }), { status: 200, headers: { 'Content-Type': 'application/json' } })
      }
      if (path.includes('/auth/me')) return new Response('', { status: 401 })
      return new Response('{}', { status: 404 })
    })
  })

  it('renders /docs without AppShell', async () => {
    const router = createRaaviRouter(createMemoryHistory())
    await router.push('/docs/DOC/intro')
    await router.isReady()
    const wrapper = mount(App, { global: { plugins: [createRaaviI18n('en'), PrimeVue, ToastService, ConfirmationService, router] } })
    await flushPromises()
    expect(wrapper.findComponent(AppShell).exists()).toBe(false)
    expect(wrapper.findComponent(PublicDocsLayout).exists()).toBe(true)
  })

  it('extractHeadings reads heading nodes', () => {
    const headings = extractHeadings({
      schema: 'raavi.doc',
      schemaVersion: 1,
      doc: {
        type: 'doc',
        content: [{ type: 'heading', attrs: { level: 2 }, content: [{ type: 'text', text: 'Title' }] }],
      },
    } as unknown as import('@/core/api/wiki').RaaviDoc)
    expect(headings).toEqual([{ id: 'h-0', level: 2, text: 'Title' }])
  })

  it('switches RTL for Persian on public layout', async () => {
    const i18n = createRaaviI18n('fa')
    const router = createRaaviRouter(createMemoryHistory())
    await router.push('/docs')
    await router.isReady()
    const wrapper = mount(PublicDocsLayout, {
      global: { plugins: [i18n, PrimeVue, router] },
    })
    const en = wrapper.findAll('[data-testid="locale-switch"] button').find((b) => b.text() === 'English')
    await en!.trigger('click')
    expect(document.documentElement.dir).toBe('ltr')
    const fa = wrapper.findAll('[data-testid="locale-switch"] button').find((b) => b.text() === 'فارسی')
    await fa!.trigger('click')
    expect(document.documentElement.dir).toBe('rtl')
  })
})

