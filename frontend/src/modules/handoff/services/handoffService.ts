import { handoffApi, type HandoffProvider } from '../api/handoff'
import { combineHandoffText, assertHandoffContentLength, type HandoffContentType } from './contentPrep'
import { writeHandoffClipboard } from './clipboard'
import { openHandoffDestination } from './navigation'

export interface HandoffTransferInput {
  provider: HandoffProvider
  content: string
  contentType: HandoffContentType
  contentTitle?: string | null
  prompt?: string | null
  customInstruction?: string | null
}

export type HandoffTransferResult =
  | { status: 'success'; tabOpened: boolean }
  | { status: 'clipboard_failed'; code: 'unsupported' | 'denied' | 'failed'; manualText: string; tabOpened: boolean }
  | { status: 'popup_blocked' }
  | { status: 'empty_content' }
  | { status: 'too_long'; length: number; max: number }

let configMax = 200_000
let configFetch: Promise<number> | null = null

export async function ensureHandoffConfig(): Promise<number> {
  if (!configFetch) {
    configFetch = (async () => {
      try {
        const cfg = await handoffApi.config()
        configMax = cfg.maxContentLength > 0 ? cfg.maxContentLength : 200_000
      } catch {
        /* keep default */
      }
      return configMax
    })()
  }
  return configFetch
}

/** Use cached limit synchronously after {@link ensureHandoffConfig} was warmed up. */
export function handoffMaxContentLength(): number {
  return configMax
}

/** @internal tests only */
export function resetHandoffConfigCacheForTests(): void {
  configMax = 200_000
  configFetch = null
}

export function buildHandoffPayload(input: HandoffTransferInput): string {
  const instructions = [input.prompt, input.customInstruction].filter((x) => x?.trim()).join('\n\n').trim() || null
  return combineHandoffText(instructions, input.content, input.contentTitle)
}

/**
 * Copy via {@link tryExecCommandCopy} before {@link beginHandoffTab} in the click handler, then pass `copiedSync`.
 */
export function validateHandoffPayload(input: HandoffTransferInput): HandoffTransferResult | null {
  const body = input.content.replace(/\r\n/g, '\n').trim()
  if (!body) return { status: 'empty_content' }
  const text = buildHandoffPayload(input)
  if (!text.trim()) return { status: 'empty_content' }
  const max = handoffMaxContentLength()
  const lenCheck = assertHandoffContentLength(text, max)
  if (!lenCheck.ok) return { status: 'too_long', length: lenCheck.length, max }
  return null
}

/** Build clipboard text for an input (after validation). */
export function handoffPayloadText(input: HandoffTransferInput): string {
  return buildHandoffPayload(input)
}

export async function completeHandoffTransfer(
  input: HandoffTransferInput,
  tab: Window | null,
  options?: { copiedSync?: boolean },
): Promise<HandoffTransferResult> {
  const invalid = validateHandoffPayload(input)
  if (invalid) return invalid
  const text = buildHandoffPayload(input)

  let copied = options?.copiedSync === true
  if (!copied) {
    const clip = await writeHandoffClipboard(text, true)
    if (!clip.ok) {
      const tabOpened = tab != null && !tab.closed
      return { status: 'clipboard_failed', code: clip.code, manualText: text, tabOpened }
    }
  }

  const tabOpened = tab != null && !tab.closed
  if (!tabOpened) return { status: 'popup_blocked' }

  void handoffApi.updatePreferences({ lastProviderId: input.provider.id }).catch(() => {})
  return { status: 'success', tabOpened: true }
}

/** Copy-only handoff (no new tab). */
export async function copyHandoffPayload(input: HandoffTransferInput, copiedSync?: boolean): Promise<HandoffTransferResult> {
  const invalid = validateHandoffPayload(input)
  if (invalid) return invalid
  const text = buildHandoffPayload(input)
  let copied = copiedSync === true
  if (!copied) {
    const clip = await writeHandoffClipboard(text, copiedSync !== false)
    if (clip.ok) copied = true
    else return { status: 'clipboard_failed', code: clip.code, manualText: text, tabOpened: false }
  }
  return { status: 'success', tabOpened: false }
}

/** Start transfer: open tab synchronously, then call `completeHandoffTransfer`. */
export function beginHandoffTab(provider: HandoffProvider): Window | null {
  return openHandoffDestination(provider.baseUrl)
}

export async function loadHandoffProviders(): Promise<HandoffProvider[]> {
  return handoffApi.providers()
}

export async function resolveDefaultProvider(
  providers: HandoffProvider[],
  pref: { preferredProviderId: string | null; lastProviderId: string | null },
): Promise<HandoffProvider | null> {
  if (!providers.length) return null
  const pick = (id: string | null) => (id ? providers.find((p) => p.id === id) : undefined)
  return pick(pref.preferredProviderId) ?? pick(pref.lastProviderId) ?? providers.find((p) => p.isDefault) ?? providers[0]!
}