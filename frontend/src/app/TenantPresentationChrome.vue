<script setup lang="ts">
/**
 * Per-tenant page chrome from host context: optional extra CSS, Google Analytics (GA4 id only — no arbitrary scripts).
 */
import { computed, onBeforeUnmount, provide, watch } from 'vue'
import { useHostStore } from '@/stores/host'
import { docClassFromPresentation, docDirFromPresentation, normalizePresentation, tenantDocChromeKey } from '@/core/runtime/tenantPresentation'

const host = useHostStore()
const presentation = computed(() => normalizePresentation(host.tenant?.presentation))

const docClass = computed(() => docClassFromPresentation(presentation.value))
const docDir = computed(() => docDirFromPresentation(presentation.value))

provide(tenantDocChromeKey, { docClass, docDir })

const STYLE_ID = 'raavi-tenant-page-css'
let gaScript: HTMLScriptElement | null = null
let gaInline: HTMLScriptElement | null = null
let gaId = ''

function applyExtraCss(css: string | null | undefined) {
  const text = css?.trim()
  const existing = document.getElementById(STYLE_ID)
  if (!text) {
    existing?.remove()
    return
  }
  const el = existing ?? Object.assign(document.createElement('style'), { id: STYLE_ID })
  el.textContent = text
  if (!existing) document.head.appendChild(el)
}

function loadAnalytics(measurementId: string | null | undefined) {
  const mid = measurementId?.trim()
  if (!mid || mid === gaId) return
  gaId = mid
  gaScript?.remove()
  gaInline?.remove()
  gaScript = document.createElement('script')
  gaScript.async = true
  gaScript.src = `https://www.googletagmanager.com/gtag/js?id=${encodeURIComponent(mid)}`
  document.head.appendChild(gaScript)
  gaInline = document.createElement('script')
  gaInline.textContent = `window.dataLayer=window.dataLayer||[];function gtag(){dataLayer.push(arguments);}gtag('js',new Date());gtag('config','${mid.replace(/'/g, "\\'")}');`
  document.head.appendChild(gaInline)
}

watch(
  presentation,
  (p) => {
    applyExtraCss(p.pageBodyExtraCss)
    loadAnalytics(p.googleAnalyticsMeasurementId)
  },
  { immediate: true, deep: true },
)

onBeforeUnmount(() => {
  document.getElementById(STYLE_ID)?.remove()
  gaScript?.remove()
  gaInline?.remove()
})
</script>

<template><span hidden aria-hidden="true" /></template>