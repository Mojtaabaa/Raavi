import { api } from './http'
import type { HomeWidgetId } from '@/modules/wiki/homeLayoutStorage'

export type HomeLayoutWidgets = Record<HomeWidgetId, boolean>

export const homeLayoutApi = {
  get: () => api<{ widgets: HomeLayoutWidgets }>('GET', '/me/home-layout'),
  put: (widgets: HomeLayoutWidgets) => api<{ widgets: HomeLayoutWidgets }>('PUT', '/me/home-layout', { widgets }),
  merge: (widgets: Partial<HomeLayoutWidgets>) => api<{ widgets: HomeLayoutWidgets }>('PUT', '/me/home-layout/merge', { widgets }),
}