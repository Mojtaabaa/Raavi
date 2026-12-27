import { afterEach, describe, expect, it } from 'vitest'
import { applyPublicPageHead } from '@/modules/public-docs/applyPublicPageHead'
import type { PublicPage } from '@/core/api/publicDocs'

function minimalPage(overrides: Partial<PublicPage> = {}): PublicPage {
  return {
    title: 'Hello',
    slug: 'hello',
    body: null,
    versionId: '11111111-1111-1111-1111-111111111111',
    versionNumber: 1,
    updatedAt: '2026-01-01T00:00:00Z',
    breadcrumbs: [],
    meta: { description: null, allowSearchIndexing: true },
    seo: {
      seoTitle: 'SEO Hello',
      description: 'Desc',
      suggestedDescription: null,
      canonicalPath: '/docs/DOC/hello',
      canonicalUrlOverride: null,
      ogImageUrl: null,
      ogImageAttachmentPath: null,
      allowSearchIndexing: true,
      noArchive: false,
      siteName: 'Docs',
      locale: 'fa',
      dateModified: '2026-01-01T00:00:00Z',
      breadcrumbsJsonLd: [],
    },
    portalRevision: 1,
    settingsRevision: 1,
    attachmentTokens: {},
    isPreview: false,
    ...overrides,
  }
}

describe('applyPublicPageHead', () => {
  afterEach(() => {
    document.head.querySelectorAll('meta, link[rel="canonical"], script#raavi-public-jsonld').forEach((n) => n.remove())
  })

  it('sets title, robots and canonical from seo', () => {
    applyPublicPageHead(minimalPage(), { spaceKey: 'DOC', title: 'Manual', siteName: 'Docs' } as never, false)
    expect(document.title).toContain('SEO Hello')
    expect(document.querySelector('meta[name="robots"]')?.getAttribute('content')).toBe('index,follow')
    const canonical = document.querySelector('link[rel="canonical"]') as HTMLLinkElement
    expect(canonical?.href).toContain('/docs/DOC/hello')
  })

  it('uses noindex when preview', () => {
    applyPublicPageHead(minimalPage(), null, true)
    expect(document.querySelector('meta[name="robots"]')?.getAttribute('content')).toContain('noindex')
  })
})