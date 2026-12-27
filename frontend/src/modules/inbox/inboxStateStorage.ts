/** Per-user inbox row state (archive / snooze) — local cache; server source in `inboxStateSync.ts`. */
export interface InboxRowState {
  archivedAt?: string
  snoozeUntil?: string
}

function scopeKey(tenantSlug: string | undefined, userId: string | undefined) {
  if (!tenantSlug || !userId) return null
  return `raavi.inbox.${tenantSlug}.${userId}`
}

function readAll(key: string | null): Record<string, InboxRowState> {
  if (!key || typeof localStorage === 'undefined') return {}
  try {
    const raw = localStorage.getItem(key)
    if (!raw) return {}
    const parsed = JSON.parse(raw) as Record<string, InboxRowState>
    return parsed && typeof parsed === 'object' ? parsed : {}
  } catch {
    return {}
  }
}

function writeAll(key: string | null, data: Record<string, InboxRowState>) {
  if (!key || typeof localStorage === 'undefined') return
  localStorage.setItem(key, JSON.stringify(data))
}

export function writeInboxStates(tenantSlug: string | undefined, userId: string | undefined, data: Record<string, InboxRowState>) {
  writeAll(scopeKey(tenantSlug, userId), data)
}

export function getInboxStates(tenantSlug: string | undefined, userId: string | undefined): Record<string, InboxRowState> {
  return readAll(scopeKey(tenantSlug, userId))
}

export function mergeInboxRowState(
  tenantSlug: string | undefined,
  userId: string | undefined,
  rowKey: string,
  patch: Partial<InboxRowState> | null,
): InboxRowState | null {
  const key = scopeKey(tenantSlug, userId)
  if (!key) return null
  const all = readAll(key)
  if (patch === null) {
    delete all[rowKey]
    writeAll(key, all)
    return null
  }
  const next: InboxRowState = { ...all[rowKey], ...patch }
  if (!next.archivedAt && !next.snoozeUntil) {
    delete all[rowKey]
    writeAll(key, all)
    return null
  }
  all[rowKey] = next
  writeAll(key, all)
  return next
}

export function isRowHidden(state: InboxRowState | undefined, now = Date.now()): boolean {
  if (!state) return false
  if (state.archivedAt) return true
  if (state.snoozeUntil) {
    const until = Date.parse(state.snoozeUntil)
    if (!Number.isNaN(until) && until > now) return true
  }
  return false
}

export function snoozeUntilFromDays(days: number): string {
  const d = new Date()
  d.setDate(d.getDate() + days)
  d.setHours(9, 0, 0, 0)
  return d.toISOString()
}