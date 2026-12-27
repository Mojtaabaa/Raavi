/** Aligns with Raavi.Wiki.Domain.Space key rules (normalize to upper, then pattern). */

const SPACE_KEY_PATTERN = /^[A-Z][A-Z0-9]{1,31}$/
const PAGE_ID_PATTERN = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i

export function normalizeSpaceKey(raw: string): string {
  return raw.trim().toUpperCase()
}

export function assertValidSpaceKey(raw: string): string {
  const key = normalizeSpaceKey(raw)
  if (!SPACE_KEY_PATTERN.test(key)) {
    throw new Error('Invalid space key format')
  }
  return key
}

export function assertValidPageId(raw: string): string {
  const id = raw.trim()
  if (!PAGE_ID_PATTERN.test(id)) {
    throw new Error('Invalid page id format')
  }
  return id.toLowerCase()
}