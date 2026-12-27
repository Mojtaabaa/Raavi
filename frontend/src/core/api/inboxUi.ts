import { api } from './http'

export type InboxFilterKey = 'all' | 'notifications' | 'approvals' | 'agents' | 'tasks' | 'captures'

export const inboxUiApi = {
  get: () => api<{ filter: InboxFilterKey; showArchived: boolean }>('GET', '/me/inbox-ui'),
  put: (body: { filter?: InboxFilterKey; showArchived?: boolean }) =>
    api<{ filter: InboxFilterKey; showArchived: boolean }>('PUT', '/me/inbox-ui', body),
}