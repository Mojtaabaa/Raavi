import { inject, type InjectionKey, type Ref } from 'vue'
import { prefixed } from '@/core/runtime/base'

export const publicAttachmentUrlsKey: InjectionKey<Ref<Record<string, string>>> = Symbol('publicAttachmentUrls')

export function publicAttachmentUrl(attachmentId: string, map: Ref<Record<string, string>> | null | undefined): string | null {
  const token = map?.value?.[attachmentId.replace(/-/g, '').toLowerCase()] ?? map?.value?.[attachmentId]
  return token ? prefixed(`/api/v1/public/docs/attachments/${encodeURIComponent(token)}`) : null
}

export function usePublicAttachmentUrls() {
  return inject(publicAttachmentUrlsKey, null)
}
