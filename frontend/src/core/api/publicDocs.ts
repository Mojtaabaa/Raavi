import { api } from './http'
import type { RaaviDoc } from './wiki'

export interface PublicSpaceListItem {
  key: string
  name: string
  description: string | null
}

export interface PublicPortalConfig {
  spaceKey: string
  title: string
  description: string | null
  defaultLocale: string
  showSearch: boolean
  showToc: boolean
  showBreadcrumbs: boolean
  showLastUpdated: boolean
  portalRevision: number
  homePageContentId: string | null
}

export interface PublicNavNode {
  title: string
  slug: string
  children: PublicNavNode[]
}

export interface PublicBreadcrumb {
  title: string
  slug: string
}

export interface PublicPage {
  title: string
  slug: string
  body: RaaviDoc | null
  versionId: string
  versionNumber: number
  updatedAt: string | null
  breadcrumbs: PublicBreadcrumb[]
  meta: { description: string | null; allowSearchIndexing: boolean }
  portalRevision: number
  settingsRevision: number
  attachmentTokens: Record<string, string>
  isPreview: boolean
}

export interface PublicSearchHit {
  title: string
  slug: string
  snippet: string
}

export interface PublicSearchResult {
  hits: PublicSearchHit[]
}

export const publicDocsApi = {
  listSpaces: () => api<PublicSpaceListItem[]>('GET', '/public/docs/spaces'),
  portal: (spaceKey: string) => api<PublicPortalConfig>('GET', `/public/docs/spaces/${encodeURIComponent(spaceKey)}`),
  navigation: (spaceKey: string) => api<PublicNavNode[]>('GET', `/public/docs/spaces/${encodeURIComponent(spaceKey)}/navigation`),
  page: (spaceKey: string, slug: string, previewToken?: string) => {
    const q = previewToken ? `?previewToken=${encodeURIComponent(previewToken)}` : ''
    return api<PublicPage>('GET', `/public/docs/spaces/${encodeURIComponent(spaceKey)}/pages/${encodeURIComponent(slug)}${q}`)
  },
  search: (spaceKey: string, q: string, limit = 20) =>
    api<PublicSearchResult>('GET', `/public/docs/spaces/${encodeURIComponent(spaceKey)}/search?q=${encodeURIComponent(q)}&limit=${limit}`),
}
