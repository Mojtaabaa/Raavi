/** P1.04 — personal quick captures (browser-local until server prefs exist). */
export type CaptureKind = 'note' | 'link' | 'task' | 'web'

export interface QuickCapture {
  id: string
  kind: CaptureKind
  title: string
  /** URL for link/web; body text for note/task. */
  body: string
  spaceKey: string | null
  createdAt: string
}

const MAX = 80

function scopeKey(tenantSlug: string | undefined, userId: string | undefined) {
  if (!tenantSlug || !userId) return null
  return `raavi.capture.${tenantSlug}.${userId}`
}

function readAll(key: string | null): QuickCapture[] {
  if (!key || typeof localStorage === 'undefined') return []
  try {
    const raw = localStorage.getItem(key)
    if (!raw) return []
    const parsed = JSON.parse(raw) as QuickCapture[]
    return Array.isArray(parsed) ? parsed : []
  } catch {
    return []
  }
}

function writeAll(key: string | null, list: QuickCapture[]) {
  if (!key || typeof localStorage === 'undefined') return
  localStorage.setItem(key, JSON.stringify(list.slice(0, MAX)))
}

export function listCaptures(tenantSlug: string | undefined, userId: string | undefined): QuickCapture[] {
  return readAll(scopeKey(tenantSlug, userId)).sort((a, b) => b.createdAt.localeCompare(a.createdAt))
}

export function replaceAllCaptures(tenantSlug: string | undefined, userId: string | undefined, list: QuickCapture[]) {
  writeAll(scopeKey(tenantSlug, userId), list)
}

export function listWebCaptures(tenantSlug: string | undefined, userId: string | undefined): QuickCapture[] {
  return listCaptures(tenantSlug, userId).filter((c) => c.kind === 'web')
}

function isUrlCaptureKind(kind: CaptureKind) {
  return kind === 'link' || kind === 'web'
}

/** Normalize URLs for duplicate detection (P2.06 client). */
export function normalizeCaptureUrl(raw: string): string {
  const trimmed = raw.trim()
  try {
    const u = new URL(trimmed)
    u.hash = ''
    let s = u.toString()
    if (s.endsWith('/') && u.pathname !== '/') s = s.slice(0, -1)
    return s.toLowerCase()
  } catch {
    return trimmed.toLowerCase()
  }
}

export function findDuplicateUrlCapture(
  tenantSlug: string | undefined,
  userId: string | undefined,
  kind: CaptureKind,
  url: string,
): QuickCapture | null {
  if (!isUrlCaptureKind(kind)) return null
  const norm = normalizeCaptureUrl(url)
  return (
    readAll(scopeKey(tenantSlug, userId)).find(
      (c) => isUrlCaptureKind(c.kind) && normalizeCaptureUrl(c.body) === norm,
    ) ?? null
  )
}

export type AddCaptureResult = { item: QuickCapture; merged: boolean }

export function addCapture(
  tenantSlug: string | undefined,
  userId: string | undefined,
  input: Omit<QuickCapture, 'id' | 'createdAt'>,
): AddCaptureResult {
  const key = scopeKey(tenantSlug, userId)
  const list = readAll(key)
  if (isUrlCaptureKind(input.kind)) {
    const norm = normalizeCaptureUrl(input.body)
    const dupIdx = list.findIndex((c) => isUrlCaptureKind(c.kind) && normalizeCaptureUrl(c.body) === norm)
    if (dupIdx >= 0) {
      const existing = list[dupIdx]!
      const updated: QuickCapture = {
        ...existing,
        kind: input.kind,
        title: input.title.trim().slice(0, 500) || existing.title,
        body: input.body.trim().slice(0, 8000),
        spaceKey: input.spaceKey ?? existing.spaceKey,
        createdAt: new Date().toISOString(),
      }
      list.splice(dupIdx, 1)
      list.unshift(updated)
      writeAll(key, list)
      return { item: updated, merged: true }
    }
  }
  const item: QuickCapture = {
    ...input,
    id: crypto.randomUUID(),
    createdAt: new Date().toISOString(),
  }
  const next = list.filter((c) => c.id !== item.id)
  next.unshift(item)
  writeAll(key, next)
  return { item, merged: false }
}

export function removeCapture(tenantSlug: string | undefined, userId: string | undefined, id: string) {
  const key = scopeKey(tenantSlug, userId)
  writeAll(
    key,
    readAll(key).filter((c) => c.id !== id),
  )
}

export function getCapture(tenantSlug: string | undefined, userId: string | undefined, id: string): QuickCapture | null {
  return readAll(scopeKey(tenantSlug, userId)).find((c) => c.id === id) ?? null
}