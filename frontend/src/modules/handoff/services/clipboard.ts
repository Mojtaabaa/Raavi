export type ClipboardWriteResult =
  | { ok: true }
  | { ok: false; code: 'unsupported' | 'denied' | 'failed' }

/** Synchronous copy (same user gesture as the click) — avoids losing activation after window.open. */
export function tryExecCommandCopy(text: string): boolean {
  if (!text.trim() || typeof document === 'undefined') return false
  try {
    const el = document.createElement('textarea')
    el.value = text
    el.setAttribute('readonly', 'true')
    el.style.cssText = 'position:fixed;inset-block-start:0;inset-inline-start:-9999px'
    document.body.appendChild(el)
    el.focus()
    el.select()
    const ok = document.execCommand('copy')
    document.body.removeChild(el)
    return ok
  } catch {
    return false
  }
}

/** Copy text for handoff — never logs content. */
export async function writeHandoffClipboard(text: string, trySyncFirst = true): Promise<ClipboardWriteResult> {
  if (!text.trim()) return { ok: false, code: 'failed' }
  if (trySyncFirst && tryExecCommandCopy(text)) return { ok: true }
  if (!navigator.clipboard?.writeText) return { ok: false, code: 'unsupported' }
  try {
    await navigator.clipboard.writeText(text)
    return { ok: true }
  } catch (e) {
    const name = e instanceof DOMException ? e.name : ''
    if (name === 'NotAllowedError' || name === 'SecurityError') return { ok: false, code: 'denied' }
    if (tryExecCommandCopy(text)) return { ok: true }
    return { ok: false, code: 'failed' }
  }
}