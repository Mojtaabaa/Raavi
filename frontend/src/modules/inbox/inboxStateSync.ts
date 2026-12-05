import { inboxStateApi, type InboxRowStateDto } from '@/core/api/inbox'
import {
  getInboxStates,
  type InboxRowState,
  writeInboxStates,
} from './inboxStateStorage'

const migratedKey = (tenantSlug: string | undefined, userId: string | undefined) =>
  tenantSlug && userId ? `raavi.inbox.migrated.${tenantSlug}.${userId}` : null

function toClient(dto: InboxRowStateDto): InboxRowState {
  return {
    ...(dto.archivedAt ? { archivedAt: dto.archivedAt } : {}),
    ...(dto.snoozeUntil ? { snoozeUntil: dto.snoozeUntil } : {}),
  }
}

function toDto(state: InboxRowState): InboxRowStateDto {
  return {
    archivedAt: state.archivedAt ?? null,
    snoozeUntil: state.snoozeUntil ?? null,
  }
}

/** Load server states, one-time upload from localStorage, keep local cache in sync. */
export async function syncInboxStates(
  tenantSlug: string | undefined,
  userId: string | undefined,
): Promise<Record<string, InboxRowState>> {
  const local = getInboxStates(tenantSlug, userId)
  const mKey = migratedKey(tenantSlug, userId)
  let server = await inboxStateApi.list()

  if (mKey && typeof localStorage !== 'undefined' && !localStorage.getItem(mKey) && Object.keys(local).length > 0) {
    const payload: Record<string, InboxRowStateDto> = {}
    for (const [k, v] of Object.entries(local)) {
      payload[k] = toDto(v)
    }
    try {
      await inboxStateApi.merge(payload)
      localStorage.setItem(mKey, new Date().toISOString())
      server = await inboxStateApi.list()
    } catch {
      /* keep local until next visit */
    }
  }

  const merged: Record<string, InboxRowState> = {}
  for (const [k, v] of Object.entries(server)) {
    merged[k] = toClient(v)
  }
  writeInboxStates(tenantSlug, userId, merged)
  return merged
}

export async function patchInboxStateRemote(
  tenantSlug: string | undefined,
  userId: string | undefined,
  rowKey: string,
  state: InboxRowState | null,
) {
  if (state === null || (!state.archivedAt && !state.snoozeUntil)) {
    await inboxStateApi.patch({ rowKey, remove: true })
  } else {
    await inboxStateApi.patch({
      rowKey,
      archivedAt: state.archivedAt ?? null,
      snoozeUntil: state.snoozeUntil ?? null,
    })
  }
  const all = getInboxStates(tenantSlug, userId)
  if (state === null || (!state.archivedAt && !state.snoozeUntil)) {
    delete all[rowKey]
  } else {
    all[rowKey] = state
  }
  writeInboxStates(tenantSlug, userId, all)
}