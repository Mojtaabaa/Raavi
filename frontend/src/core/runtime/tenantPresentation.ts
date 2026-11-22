import { type ComputedRef, type InjectionKey } from 'vue'
import type { TenantPublicPresentation } from '@/core/api/hostContext'

export type TenantDocChrome = {
  docClass: ComputedRef<string>
  docDir: ComputedRef<'auto' | 'rtl' | 'ltr'>
}

export const tenantDocChromeKey: InjectionKey<TenantDocChrome> = Symbol('tenantDocChrome')

export function normalizePresentation(p?: TenantPublicPresentation | null): TenantPublicPresentation {
  return {
    pageBodyExtraClass: p?.pageBodyExtraClass ?? null,
    pageBodyDirection: p?.pageBodyDirection ?? 'auto',
    pageBodyExtraCss: p?.pageBodyExtraCss ?? null,
    googleAnalyticsMeasurementId: p?.googleAnalyticsMeasurementId ?? null,
  }
}

export function docClassFromPresentation(p?: TenantPublicPresentation | null, compact?: boolean): string {
  const extra = p?.pageBodyExtraClass?.trim()
  const base = extra ? `raavi-doc ${extra}` : 'raavi-doc'
  return compact ? `${base} compact` : base
}

export function docDirFromPresentation(p?: TenantPublicPresentation | null): 'auto' | 'rtl' | 'ltr' {
  const d = p?.pageBodyDirection ?? 'auto'
  return d === 'rtl' || d === 'ltr' ? d : 'auto'
}