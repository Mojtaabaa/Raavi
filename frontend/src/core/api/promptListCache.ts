import { promptsApi, type PromptFilter, type PromptPage } from './prompts'

const TTL_MS = 60_000
const store = new Map<string, { at: number; data: PromptPage }>()

function cacheKey(f: PromptFilter): string {
  const parts: string[] = [f.scope, f.q ?? '', f.categoryId ?? '', f.context ?? '', f.status ?? '', f.language ?? '', f.tag ?? '', f.sort ?? '', String(f.skip ?? 0), String(f.take ?? 25)]
  return parts.join('|')
}

export async function cachedPromptList(f: PromptFilter): Promise<PromptPage> {
  const key = cacheKey(f)
  const hit = store.get(key)
  if (hit && Date.now() - hit.at < TTL_MS) {
    return hit.data
  }

  const data = await promptsApi.list(f)
  store.set(key, { at: Date.now(), data })
  return data
}

export function invalidatePromptListCache(): void {
  store.clear()
}