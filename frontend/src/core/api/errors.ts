import { ApiError } from './http'

type Translate = (key: string) => string
type HasKey = (key: string) => boolean

/** Localized message for an API error code (`errors.<code>`), falling back to a generic message. Never shows raw server text. */
export function errorMessage(error: unknown, t: Translate, te: HasKey): string {
  if (error instanceof ApiError) {
    const hideServerText =
      error.status >= 500 || error.code.startsWith('internal.') || error.code.startsWith('http.5')
    if (hideServerText) {
      const key = `errors.${error.code}`
      if (te(key)) {
        const msg = t(key)
        return error.detail ? `${msg} (${error.detail})` : msg
      }
      return t('errors.generic')
    }
    const key = `errors.${error.code}`
    if (te(key)) {
      const msg = t(key)
      return error.detail ? `${msg} (${error.detail})` : msg
    }
    if (error.message && error.message !== error.code) {
      return error.detail ? `${error.message} — ${error.detail}` : error.message
    }
    return `${t('errors.generic')} [${error.code}]`
  }
  if (error instanceof Error) {
    const key = `errors.${error.message}`
    if (te(key)) return t(key)
  }
  return t('errors.generic')
}

/**
 * What the user can DO about an error: numbered steps from `errorHelp.<code>.1…n`. Empty when nothing more can be said than the message itself.
 * (Shown by ErrorHelp.vue; the steps are written for people, not for developers.)
 */
export function errorSteps(error: unknown, t: Translate, te: HasKey): string[] {
  const code =
    error instanceof ApiError ? error.code : error instanceof Error && error.message.includes('.') ? error.message : null
  if (!code) return []
  const steps: string[] = []
  for (let i = 1; i <= 8; i++) {
    const key = `errorHelp.${code}.${i}`
    if (!te(key)) break
    steps.push(t(key))
  }
  return steps
}
