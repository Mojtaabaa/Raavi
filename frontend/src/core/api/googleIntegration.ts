import { api } from './http'

export interface GoogleTaskItem {
  id: string
  title: string
  notes?: string | null
  due?: string | null
  status?: string | null
  webUrl?: string | null
}

export interface MicrosoftTodoItem {
  id: string
  title: string
  body?: string | null
  dueDate?: string | null
  status?: string | null
  webUrl?: string | null
}

export const googleIntegrationApi = {
  tasks: () => api<GoogleTaskItem[]>('GET', '/integrations/google/tasks'),
}

export const microsoftIntegrationApi = {
  todoTasks: () => api<MicrosoftTodoItem[]>('GET', '/integrations/microsoft/todo/tasks'),
}