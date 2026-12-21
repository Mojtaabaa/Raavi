import { wikiApi } from '@/core/api/wiki'

const scopeKey = (tenantSlug: string | undefined, userId: string | undefined) =>
  tenantSlug && userId ? `${tenantSlug}:${userId}` : null

let mergedScope: string | null = null
let mergeDone = false

function resetSession(tenantSlug: string | undefined, userId: string | undefined) {
  const scope = scopeKey(tenantSlug, userId)
  if (scope !== mergedScope) {
    mergedScope = scope
    mergeDone = false
  }
}

/** Once per session after sign-in: copy guest highlight rows (cookie) into the member account. */
export async function ensureGuestHighlightsMerged(
  tenantSlug: string | undefined,
  userId: string | undefined,
): Promise<{ pagesMerged: number; highlightsAdded: number } | null> {
  if (!userId) return null
  resetSession(tenantSlug, userId)
  if (mergeDone) return null
  mergeDone = true
  try {
    return await wikiApi.mergeGuestHighlights()
  } catch {
    mergeDone = false
    return null
  }
}

/** @internal tests */
export function resetGuestHighlightMergeState() {
  mergedScope = null
  mergeDone = false
}