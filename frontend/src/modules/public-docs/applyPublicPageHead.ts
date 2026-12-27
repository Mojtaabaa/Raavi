import type { PublicPage, PublicPortalConfig } from '@/core/api/publicDocs'

function upsertMeta(name: string, content: string, attr: 'name' | 'property' = 'name') {
  const sel = `meta[${attr}="${name}"]`
  let el = document.querySelector(sel)
  if (!el) {
    el = document.createElement('meta')
    el.setAttribute(attr, name)
    document.head.appendChild(el)
  }
  el.setAttribute('content', content)
}

function upsertLink(rel: string, href: string) {
  const sel = `link[rel="${rel}"]`
  let el = document.querySelector(sel) as HTMLLinkElement | null
  if (!el) {
    el = document.createElement('link')
    el.rel = rel
    document.head.appendChild(el)
  }
  el.href = href
}

function upsertJsonLd(id: string, data: unknown) {
  const sel = `script#${id}`
  let el = document.querySelector(sel) as HTMLScriptElement | null
  if (!el) {
    el = document.createElement('script')
    el.id = id
    el.type = 'application/ld+json'
    document.head.appendChild(el)
  }
  el.textContent = JSON.stringify(data)
}

export function applyPublicPageHead(page: PublicPage, portal: PublicPortalConfig | null | undefined, isPreview: boolean) {
  const seo = page.seo
  const siteName = seo?.siteName ?? portal?.siteName ?? portal?.title ?? ''
  document.title = siteName ? `${seo?.seoTitle ?? page.title} · ${siteName}` : (seo?.seoTitle ?? page.title)
  document.documentElement.lang = seo?.locale ?? portal?.defaultLocale ?? document.documentElement.lang

  const desc = seo?.description ?? page.meta.description ?? page.title
  upsertMeta('description', desc)
  const indexable = (seo?.allowSearchIndexing ?? page.meta.allowSearchIndexing) && !isPreview
  const robotsParts = indexable ? ['index', 'follow'] : ['noindex', 'nofollow']
  if (seo?.noArchive) robotsParts.push('noarchive')
  upsertMeta('robots', robotsParts.join(','))

  const origin = window.location.origin
  const canonical = seo?.canonicalUrlOverride?.trim() || `${origin}${seo?.canonicalPath ?? window.location.pathname}`
  upsertLink('canonical', canonical)

  const ogTitle = seo?.seoTitle ?? page.title
  upsertMeta('og:title', ogTitle, 'property')
  upsertMeta('og:description', desc, 'property')
  upsertMeta('og:url', canonical, 'property')
  upsertMeta('og:type', 'article', 'property')
  if (siteName) upsertMeta('og:site_name', siteName, 'property')

  const ogImage =
    seo?.ogImageUrl?.trim() ||
    (seo?.ogImageAttachmentPath ? `${origin}${seo.ogImageAttachmentPath}` : portal?.defaultOgImageUrl?.trim()) ||
    ''
  if (ogImage) {
    upsertMeta('og:image', ogImage, 'property')
    upsertMeta('twitter:card', 'summary_large_image')
    upsertMeta('twitter:image', ogImage)
  } else {
    upsertMeta('twitter:card', 'summary')
  }
  upsertMeta('twitter:title', ogTitle)
  upsertMeta('twitter:description', desc)

  const crumbs = seo?.breadcrumbsJsonLd ?? page.breadcrumbs
  const items = crumbs.map((c, i) => ({
    '@type': 'ListItem',
    position: i + 1,
    name: c.title,
    item: `${origin}/docs/${portal?.spaceKey ?? ''}/${c.slug}`,
  }))
  items.push({
    '@type': 'ListItem',
    position: items.length + 1,
    name: page.title,
    item: canonical,
  })
  upsertJsonLd('raavi-public-jsonld', {
    '@context': 'https://schema.org',
    '@type': 'WebPage',
    name: ogTitle,
    description: desc,
    url: canonical,
    inLanguage: seo?.locale ?? portal?.defaultLocale,
    dateModified: seo?.dateModified ?? page.updatedAt ?? undefined,
    breadcrumb: { '@type': 'BreadcrumbList', itemListElement: items },
  })
}

export function applyMemberPageHead(title: string, seoTitle?: string | null) {
  document.title = seoTitle?.trim() || title
  upsertMeta('robots', 'noindex,nofollow')
}