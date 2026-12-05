import type { Router } from 'vue-router'
import type { QuickCapture } from '@/modules/capture/quickCaptureStorage'
import { removeCaptureRemote } from '@/modules/capture/captureSync'
import { listRecentPages } from '@/modules/wiki/pagePinsStorage'

export function resolveCaptureSpace(
  cap: QuickCapture,
  tenantSlug: string | undefined,
  userId: string | undefined,
): string | null {
  return cap.spaceKey ?? listRecentPages(tenantSlug, userId)[0]?.spaceKey ?? null
}

export function startWebImport(
  router: Router,
  cap: QuickCapture,
  tenantSlug: string | undefined,
  userId: string | undefined,
  remove = true,
) {
  if (cap.kind !== 'web' && cap.kind !== 'link') return false
  const key = resolveCaptureSpace(cap, tenantSlug, userId)
  if (!key) return false
  void router.push({
    name: 'page-create',
    params: { key },
    query: { webImport: cap.body.trim() },
  })
  if (remove) void removeCaptureRemote(tenantSlug, userId, cap.id)
  return true
}

export function startPageFromNote(
  router: Router,
  cap: QuickCapture,
  tenantSlug: string | undefined,
  userId: string | undefined,
  remove = true,
) {
  if (cap.kind !== 'note') return false
  const key = resolveCaptureSpace(cap, tenantSlug, userId)
  if (!key) return false
  const title = cap.title.trim() || cap.body.trim().split(/\r?\n/)[0]?.trim() || ''
  void router.push({
    name: 'page-create',
    params: { key },
    query: {
      ...(title ? { captureTitle: title.slice(0, 500) } : {}),
      ...(cap.body.trim() ? { captureBody: cap.body.trim().slice(0, 20_000) } : {}),
    },
  })
  if (remove) void removeCaptureRemote(tenantSlug, userId, cap.id)
  return true
}

export function startTaskFromCapture(
  router: Router,
  cap: QuickCapture,
  tenantSlug: string | undefined,
  userId: string | undefined,
  remove = true,
) {
  if (cap.kind !== 'task') return false
  const key = resolveCaptureSpace(cap, tenantSlug, userId)
  if (!key) return false
  void router.push({
    name: 'space-tasks',
    params: { key },
    query: {
      new: '1',
      title: cap.title.slice(0, 500),
      ...(cap.body.trim() ? { notes: cap.body.trim().slice(0, 4000) } : {}),
    },
  })
  if (remove) void removeCaptureRemote(tenantSlug, userId, cap.id)
  return true
}

export function openQuickCapture(router: Router, cap: QuickCapture, tenantSlug: string | undefined, userId: string | undefined) {
  if (cap.kind === 'link' || cap.kind === 'web') {
    try {
      const u = new URL(cap.body.trim())
      if (u.protocol === 'http:' || u.protocol === 'https:') {
        window.open(u.toString(), '_blank', 'noopener,noreferrer')
      }
    } catch {
      /* ignore */
    }
  }
  if (cap.kind === 'web') {
    startWebImport(router, cap, tenantSlug, userId)
    return
  }
  if (cap.kind === 'task') {
    startTaskFromCapture(router, cap, tenantSlug, userId)
    return
  }
  if (cap.kind === 'note') {
    startPageFromNote(router, cap, tenantSlug, userId)
  }
}