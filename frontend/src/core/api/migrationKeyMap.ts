/** Match `SourceKeys.SpaceKey` in ConfluenceMigrationJob (suggested target when a source key collides). */
export function suggestRaaviSpaceKey(confluenceKey: string): string {
  let k = confluenceKey.toUpperCase().replace(/[^A-Z0-9]/g, '')
  if (k.length === 0 || !/^[A-Z]/.test(k)) k = `S${k}`
  if (k.length < 2) k = `${k}X`
  return k.slice(0, 32)
}

/** Lines for `keyMap` textarea from a dry-run / completed report (conflicts only). */
export function keyMapSuggestionLines(spaces: { sourceKey: string; raaviKey: string | null; keyConflict: boolean }[]): string[] {
  const lines: string[] = []
  for (const s of spaces) {
    if (!s.keyConflict) continue
    const target = (s.raaviKey?.trim() || suggestRaaviSpaceKey(s.sourceKey)).toUpperCase()
    lines.push(`${s.sourceKey}=${target}`)
  }
  return [...new Set(lines)]
}

export function mergeKeyMapText(current: string, lines: string[]): string {
  const map = new Map<string, string>()
  for (const raw of current.split('\n')) {
    const i = raw.indexOf('=')
    if (i <= 0) continue
    const k = raw.slice(0, i).trim()
    const v = raw.slice(i + 1).trim()
    if (k && v) map.set(k, v)
  }
  for (const line of lines) {
    const i = line.indexOf('=')
    if (i <= 0) continue
    const k = line.slice(0, i).trim()
    const v = line.slice(i + 1).trim()
    if (k && v) map.set(k, v)
  }
  return [...map.entries()].map(([k, v]) => `${k}=${v}`).join('\n')
}