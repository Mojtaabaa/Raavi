import { palette } from '@primeuix/themes'

/**
 * Colour themes (Phase 14). A theme is a handful of numbers; the CSS variables of the design tokens, the PrimeVue primary and surface
 * scales and the icon colour are all derived from them, so every component and icon follows the theme. `light` and `dark` are the
 * built-in token sets (no overrides); `system` follows the device.
 */
export type ThemeId = 'system' | 'light' | 'dark' | 'material' | 'materialdark' | 'chocolate' | 'ocean' | 'forest' | 'rose' | 'midnight' | 'contrast' | 'amber' | 'slate' | 'violet' | 'ruby' | 'nordic' | 'sunset'

export interface ThemeDef {
  id: ThemeId
  dark: boolean
  /** HSL hue/saturation of the tinted greys. Absent = built-in tokens. */
  hue?: number
  sat?: number
  primary?: string
  /** Fully custom colours (high contrast). */
  fixed?: { bg: string; surface: string; border: string; text: string; muted: string; icon: string }
  /** Colour swatches for the picker: background, surface, accent. */
  swatch: [string, string, string]
  /**
   * Border-radius style. 'sharp' = tight corners (3/6/10 px), 'rounded' = default (6/10/14 px),
   * 'pill' = very rounded (12/20/999 px). Material themes override this via CSS instead.
   */
  radius?: 'sharp' | 'rounded' | 'pill'
  /**
   * Shadow style. 'flat' = no shadows (clean, minimal), 'default' = standard, 'soft' = diffused larger shadows.
   */
  shadow?: 'flat' | 'default' | 'soft'
}

export const THEMES: readonly ThemeDef[] = [
  { id: 'system', dark: false, swatch: ['#f7f8fa', '#161c25', '#0d9488'] },
  { id: 'light', dark: false, swatch: ['#f7f8fa', '#ffffff', '#0d9488'] },
  { id: 'dark', dark: true, swatch: ['#0f141b', '#161c25', '#2dd4bf'] },
  // Material Design 3 baseline palette (purple) with its tonal surfaces; rounded corners and elevation come from tokens.css ([data-theme^='material']).
  { id: 'material', dark: false, hue: 280, sat: 8, primary: '#6750a4', fixed: { bg: '#fef7ff', surface: '#ffffff', border: '#cac4d0', text: '#1d1b20', muted: '#49454f', icon: '#6750a4' }, swatch: ['#fef7ff', '#f3edf7', '#6750a4'] },
  { id: 'materialdark', dark: true, hue: 280, sat: 8, primary: '#d0bcff', fixed: { bg: '#141218', surface: '#211f26', border: '#49454f', text: '#e6e0e9', muted: '#cac4d0', icon: '#d0bcff' }, swatch: ['#141218', '#211f26', '#d0bcff'] },
  { id: 'chocolate', dark: true, hue: 22, sat: 34, primary: '#d08c52', swatch: ['#1f1511', '#2c1f19', '#d08c52'] },
  { id: 'midnight', dark: true, hue: 228, sat: 45, primary: '#7f8fff', swatch: ['#0b1020', '#131a2f', '#7f8fff'] },
  { id: 'ocean', dark: false, hue: 205, sat: 50, primary: '#0b7fb8', swatch: ['#eaf4fa', '#ffffff', '#0b7fb8'] },
  { id: 'forest', dark: false, hue: 140, sat: 32, primary: '#2e7d4f', swatch: ['#eff6f0', '#ffffff', '#2e7d4f'] },
  { id: 'rose', dark: false, hue: 340, sat: 48, primary: '#d6336c', swatch: ['#fdf0f4', '#ffffff', '#d6336c'] },
  { id: 'contrast', dark: false, primary: '#0033cc', fixed: { bg: '#ffffff', surface: '#ffffff', border: '#000000', text: '#000000', muted: '#262626', icon: '#0033cc' }, radius: 'sharp', shadow: 'flat', swatch: ['#ffffff', '#ffffff', '#0033cc'] },
  // — New themes —
  // Amber: warm golden light theme.
  { id: 'amber', dark: false, hue: 38, sat: 55, primary: '#d97706', swatch: ['#fffbeb', '#ffffff', '#d97706'] },
  // Slate: cool steel-blue light theme, clean and corporate.
  { id: 'slate', dark: false, hue: 215, sat: 38, primary: '#3b6fa0', shadow: 'flat', swatch: ['#f0f4f8', '#ffffff', '#3b6fa0'] },
  // Violet: rich purple dark theme.
  { id: 'violet', dark: true, hue: 258, sat: 52, primary: '#a78bfa', swatch: ['#120e1e', '#1b1530', '#a78bfa'] },
  // Ruby: deep jewel-red dark theme.
  { id: 'ruby', dark: true, hue: 350, sat: 44, primary: '#f07070', swatch: ['#1a0d0f', '#261318', '#f07070'] },
  // Nordic: ultra-clean Scandinavian near-white, very low saturation, flat shadows.
  { id: 'nordic', dark: false, hue: 210, sat: 12, primary: '#4a7fa5', radius: 'rounded', shadow: 'flat', swatch: ['#f4f6f8', '#ffffff', '#4a7fa5'] },
  // Sunset: warm orange-red dark theme, vivid.
  { id: 'sunset', dark: true, hue: 18, sat: 60, primary: '#fb923c', swatch: ['#1a0f08', '#271508', '#fb923c'] },
]

export const THEME_IDS: readonly ThemeId[] = THEMES.map((t) => t.id)
export const isThemeId = (value: unknown): value is ThemeId => typeof value === 'string' && (THEME_IDS as readonly string[]).includes(value)

const hsl = (h: number, s: number, l: number): string => {
  const a = (s / 100) * Math.min(l / 100, 1 - l / 100)
  const f = (n: number) => {
    const k = (n + h / 30) % 12
    const c = l / 100 - a * Math.max(-1, Math.min(k - 3, Math.min(9 - k, 1)))
    return Math.round(255 * c).toString(16).padStart(2, '0')
  }
  return `#${f(0)}${f(8)}${f(4)}`
}

const mix = (a: [number, number, number], b: [number, number, number], t: number): string =>
  '#' + a.map((v, i) => Math.round(v + (b[i]! - v) * t).toString(16).padStart(2, '0')).join('')

const rgb = (hex: string): [number, number, number] => [parseInt(hex.slice(1, 3), 16), parseInt(hex.slice(3, 5), 16), parseInt(hex.slice(5, 7), 16)]

/** Mix weights of the PrimeVue surface scale between white (0) and the tinted near-black (1), taken from the Aura zinc scale. */
const SURFACE_STEPS: Record<string, number> = { 50: 0.02, 100: 0.045, 200: 0.11, 300: 0.17, 400: 0.37, 500: 0.55, 600: 0.7, 700: 0.77, 800: 0.88, 900: 0.94, 950: 1 }

const RADIUS_PRESETS: Record<NonNullable<ThemeDef['radius']>, [string, string, string]> = {
  sharp:   ['3px',  '6px',   '10px'],
  rounded: ['6px',  '10px',  '14px'],
  pill:    ['12px', '20px', '999px'],
}

const SHADOW_PRESETS: Record<NonNullable<ThemeDef['shadow']>, [string, string]> = {
  flat:    ['none', 'none'],
  default: ['0 1px 2px rgb(15 23 42 / 0.06), 0 1px 3px rgb(15 23 42 / 0.08)', '0 4px 12px rgb(15 23 42 / 0.08)'],
  soft:    ['0 2px 8px rgb(15 23 42 / 0.06)', '0 8px 24px rgb(15 23 42 / 0.09)'],
}

/** The CSS custom properties (name → value) a theme sets on the document element. Empty for the built-in light/dark/system. */
export function themeVariables(def: ThemeDef): Record<string, string> {
  if (!def.primary) return {}
  const vars: Record<string, string> = {}
  const primary = palette(def.primary) as Record<string, string>
  for (const [step, value] of Object.entries(primary)) vars[`--p-primary-${step}`] = value
  const hue = def.hue ?? 0
  const sat = def.sat ?? 0
  const darkEnd = rgb(hsl(hue, Math.min(sat, 40), def.dark ? 7 : 8))
  for (const [step, t] of Object.entries(SURFACE_STEPS)) vars[`--p-surface-${step}`] = mix([255, 255, 255], darkEnd, t)
  vars['--p-surface-0'] = '#ffffff'
  if (def.fixed) {
    Object.assign(vars, {
      '--raavi-bg': def.fixed.bg,
      '--raavi-surface': def.fixed.surface,
      '--raavi-border': def.fixed.border,
      '--raavi-text': def.fixed.text,
      '--raavi-text-muted': def.fixed.muted,
      '--raavi-icon': def.fixed.icon,
    })
  } else if (def.dark) {
    Object.assign(vars, {
      '--raavi-bg': hsl(hue, sat, 8),
      '--raavi-surface': hsl(hue, sat, 12),
      '--raavi-border': hsl(hue, sat * 0.8, 23),
      '--raavi-text': hsl(hue, 18, 93),
      '--raavi-text-muted': hsl(hue, 12, 76),
      '--raavi-icon': primary['300']!,
    })
  } else {
    Object.assign(vars, {
      '--raavi-bg': hsl(hue, sat * 0.9, 95.5),
      '--raavi-surface': hsl(hue, sat * 0.4, 99),
      '--raavi-border': hsl(hue, sat * 0.5, 85),
      '--raavi-text': hsl(hue, 40, 12),
      '--raavi-text-muted': hsl(hue, 14, 36),
      '--raavi-icon': def.primary,
    })
  }
  if (def.radius) {
    const [sm, md, lg] = RADIUS_PRESETS[def.radius]
    vars['--raavi-radius-sm'] = sm
    vars['--raavi-radius-md'] = md
    vars['--raavi-radius-lg'] = lg
  }
  if (def.shadow) {
    const [s1, s2] = SHADOW_PRESETS[def.shadow]
    vars['--raavi-shadow-1'] = s1
    vars['--raavi-shadow-2'] = s2
  }
  return vars
}

const applied = new Set<string>()

/** Applies a theme to the document: dark class, `data-theme`, colour-scheme and the derived variables. Idempotent. */
export function applyThemeToDocument(id: ThemeId, prefersDark: boolean, root: HTMLElement = document.documentElement): { dark: boolean } {
  const def = THEMES.find((t) => t.id === id) ?? THEMES[0]!
  const dark = id === 'system' ? prefersDark : def.dark
  root.classList.toggle('raavi-dark', dark)
  root.dataset.theme = id
  root.style.colorScheme = dark ? 'dark' : 'light'
  for (const name of applied) root.style.removeProperty(name)
  applied.clear()
  for (const [name, value] of Object.entries(themeVariables(def))) {
    root.style.setProperty(name, value)
    applied.add(name)
  }
  return { dark }
}
