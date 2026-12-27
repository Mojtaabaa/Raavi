import { api } from './http'

export interface InboxRowStateDto {
  archivedAt: string | null
  snoozeUntil: string | null
}

export const inboxStateApi = {
  list: () => api<Record<string, InboxRowStateDto>>('GET', '/me/inbox-states'),
  patch: (body: { rowKey: string; archivedAt?: string | null; snoozeUntil?: string | null; remove?: boolean }) =>
    api<InboxRowStateDto>('PATCH', '/me/inbox-states', body),
  merge: (states: Record<string, InboxRowStateDto>) => api<{ merged: number }>('PUT', '/me/inbox-states/merge', { states }),
}