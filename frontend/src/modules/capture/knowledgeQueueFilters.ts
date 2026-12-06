import type { QuickCapture } from './quickCaptureStorage'

export type CaptureKindFilter = 'all' | QuickCapture['kind']

export function filterCaptures(
  items: QuickCapture[],
  kind: CaptureKindFilter,
  query: string,
): QuickCapture[] {
  const q = query.trim().toLowerCase()
  return items.filter((cap) => {
    if (kind !== 'all' && cap.kind !== kind) return false
    if (!q) return true
    const hay = `${cap.title}\n${cap.body}`.toLowerCase()
    return hay.includes(q)
  })
}