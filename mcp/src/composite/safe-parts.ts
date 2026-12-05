import { toolErrorText } from '../errors.js'

export interface CompositePart<T> {
  label: string
  data?: T
  error?: string
}

/** Fetch one REST slice; failures become partial errors so the composite can still return other parts. */
export async function fetchPart<T>(label: string, fn: () => Promise<T>): Promise<CompositePart<T>> {
  try {
    return { label, data: await fn() }
  } catch (e) {
    return { label, error: toolErrorText(e) }
  }
}

export function formatComposite(parts: Record<string, CompositePart<unknown>>): { parts: Record<string, unknown>; partialErrors: { part: string; error: string }[] } {
  const out: Record<string, unknown> = {}
  const partialErrors: { part: string; error: string }[] = []
  for (const [key, p] of Object.entries(parts)) {
    if (p.error) partialErrors.push({ part: key, error: p.error })
    else if (p.data !== undefined) out[key] = p.data
  }
  return { parts: out, partialErrors }
}