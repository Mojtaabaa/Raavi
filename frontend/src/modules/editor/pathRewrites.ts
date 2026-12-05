import { wikiApi } from '@/core/api/wiki'

export interface PathRewrite {
  prefix: string
  baseUrl: string
}

let rules: PathRewrite[] = []
let loaded: Promise<void> | null = null

export function invalidatePathRewrites(): void {
  rules = []
  loaded = null
}

/** Loads configured path-prefix → base URL rewrites (non-secret) once per session. */
export function ensurePathRewrites(): Promise<void> {
  if (!loaded) {
    loaded = wikiApi.linkRewrites()
      .then((list) => {
        rules = [...list]
          .map((r) => ({ prefix: r.prefix.replace(/\/+$/, ''), baseUrl: r.baseUrl.replace(/\/+$/, '') }))
          .filter((r) => r.prefix && r.baseUrl)
          .sort((a, b) => b.prefix.length - a.prefix.length)
      })
      .catch(() => {
        rules = []
      })
  }
  return loaded
}

export function configuredPathPrefixes(): string[] {
  return rules.map((r) => r.prefix)
}

export function getPathRewriteRules(): ReadonlyArray<PathRewrite> {
  return rules
}

function tryMatchRule(rule: PathRewrite, candidate: string): string | null {
  if (candidate.length === rule.prefix.length && candidate.toLowerCase() === rule.prefix.toLowerCase()) {
    if (!rule.prefix.includes('/')) return null
    return `${rule.baseUrl}/`
  }
  if (candidate.length > rule.prefix.length && candidate.toLowerCase().startsWith(rule.prefix.toLowerCase()) && candidate[rule.prefix.length] === '/') {
    return rule.baseUrl + candidate.slice(rule.prefix.length)
  }
  return null
}

function rewriteCandidates(href: string): string[] {
  const candidates = [href]
  try {
    const url = new URL(href)
    if (url.protocol === 'http:' || url.protocol === 'https:') {
      const path = url.pathname === '/' ? '' : url.pathname
      const tail = `${url.search}${url.hash}`
      candidates.push(`${url.protocol}//${url.host}${path}${tail}`)
      candidates.push(`${url.host}${path}${tail}`)
    }
  } catch {
    /* relative / path-prefix href */
  }
  return candidates
}

/** Maps path-prefix and absolute http(s) hrefs to a configured base URL when a rule matches. */
export function rewritePathHref(href: string): string | null {
  if (!href || href !== href.trim() || href.includes('\\')) return null
  for (const rule of rules) {
    for (const candidate of rewriteCandidates(href)) {
      const q = candidate.search(/[?#]/)
      const pathOnly = q >= 0 ? candidate.slice(0, q) : candidate
      const suffix = q >= 0 ? candidate.slice(q) : ''
      const out = tryMatchRule(rule, pathOnly)
      if (out) return out + suffix
    }
  }
  return null
}

/** Relative path-prefix style href (no scheme) — safe for read-only links; matches server LooksLikePathPrefixCandidate. */
export function looksLikePathPrefixHref(href: string): boolean {
  if (!href || href !== href.trim() || href.includes('\\')) return false
  if (href.startsWith('/') || href.startsWith('#')) return false
  if (href.includes('://') || href.startsWith('//') || href.includes(':')) return false
  if (/[\u0000-\u001f]/.test(href) || /\s/.test(href)) return false
  return href.includes('/')
}

export function isConfiguredPathHref(href: string): boolean {
  if (!href || href !== href.trim() || href.includes('\\')) return false
  if (href.includes('://') || href.startsWith('//')) {
    return rewritePathHref(href) !== null
  }
  if (!href.includes('/')) return false
  return rewritePathHref(href) !== null
}

/** Test helper: replace rules without hitting the API. */
export function setPathRewritesForTests(list: PathRewrite[]): void {
  rules = [...list]
  loaded = Promise.resolve()
}