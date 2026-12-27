import { inboxUiApi, type InboxFilterKey } from '@/core/api/inboxUi'

export async function loadInboxUiPrefs(): Promise<{ filter: InboxFilterKey; showArchived: boolean } | null> {
  try {
    return await inboxUiApi.get()
  } catch {
    return null
  }
}

export async function saveInboxUiPrefs(filter: InboxFilterKey, showArchived: boolean) {
  try {
    await inboxUiApi.put({ filter, showArchived })
  } catch {
    /* local UI still works */
  }
}