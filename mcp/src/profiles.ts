import type { McpProfile } from './config.js'
import { PROMPT_HUB_TOOLS } from './prompts/tools.js'
import { EKOS_READ_TOOLS } from './ekos/tools.js'
import { INBOX_READ_TOOLS } from './inbox/tools.js'
import { PHASE_9_COMPOSITE_TOOLS } from './composite/phase9-tools.js'

export const AGENT_OPERATION_CORE = [
  'prepare_agent_operation',
  'get_agent_operation',
  'commit_agent_operation',
  'cancel_agent_operation',
] as const

export const WIKI_WRITE_TOOLS = [
  'create_page',
  'update_page',
  'move_page',
  'add_page_label',
  'set_page_custom_fields',
  'add_page_comment',
  'append_to_page',
  'publish_page',
  'set_page_restrictions',
] as const

export const AGENT_WRITE_TOOLS = [...AGENT_OPERATION_CORE, ...WIKI_WRITE_TOOLS] as const

export const KNOWLEDGE_READ_TOOLS = [
  'search_pages',
  'ask_raavi',
  'get_page',
  'get_page_summary',
  'get_space_info',
  'get_page_tree',
  'get_related_pages',
  'get_page_history',
  'compare_page_versions',
] as const

export type KnowledgeReadTool = (typeof KNOWLEDGE_READ_TOOLS)[number]

export const TASK_READ_TOOLS = [
  'search_tasks',
  'get_task',
  'get_my_tasks',
  'get_task_subtasks',
  'get_task_dependencies',
  'get_task_time_entries',
  'get_task_workload',
] as const

export const TASK_WRITE_TOOLS = [
  'create_task',
  'update_task',
  'assign_task',
  'change_task_status',
  'add_task_comment',
  'log_task_time',
] as const

export const CALENDAR_READ_TOOLS = [
  'get_calendar_events',
  'get_my_schedule',
  'get_meeting_details',
  'check_availability',
] as const

export const CALENDAR_WRITE_TOOLS = [
  'create_calendar_event',
  'update_calendar_event',
  'cancel_calendar_event',
] as const

export const GOVERNANCE_READ_TOOLS = [
  'get_knowledge_maintenance',
  'get_content_review_due',
  'get_page_governance',
] as const

export const INTEGRATION_READ_TOOLS = [
  'list_issue_connectors',
  'lookup_external_issue',
  'search_jira_issues',
  'get_page_jira_links',
] as const

export const GOVERNANCE_WRITE_TOOLS = [
  'create_knowledge_relation',
  'remove_knowledge_relation',
  'update_page_governance',
] as const

export const JIRA_WRITE_TOOLS = [
  'link_jira_issue_to_page',
  'unlink_jira_issue_from_page',
  'create_jira_issue',
] as const

export const TASK_JIRA_WRITE_TOOLS = [
  'link_jira_issue_to_task',
  'unlink_jira_issue_from_task',
  'create_jira_issue_for_task',
] as const

/** Phase 5 — read-only orchestration over existing REST (partial errors per slice). */
/** Phase 6 — tenant administrator diagnostics (AdminAgent profile only). */
export const ADMIN_READ_TOOLS = [
  'get_indexing_status',
  'get_platform_health',
  'get_agent_operations_summary',
] as const

export const COMPOSITE_READ_TOOLS = [
  'analyze_project_context',
  'review_knowledge_quality',
  'project_status_report',
  'doc_vs_jira_coverage',
  'missing_knowledge_links',
  'page_knowledge_quality',
  'batch_review_due_knowledge_quality',
  ...PHASE_9_COMPOSITE_TOOLS,
] as const

export type TaskReadTool = (typeof TASK_READ_TOOLS)[number]
export type CalendarReadTool = (typeof CALENDAR_READ_TOOLS)[number]
export type TaskWriteTool = (typeof TASK_WRITE_TOOLS)[number]
export type CalendarWriteTool = (typeof CALENDAR_WRITE_TOOLS)[number]
export type GovernanceReadTool = (typeof GOVERNANCE_READ_TOOLS)[number]
export type IntegrationReadTool = (typeof INTEGRATION_READ_TOOLS)[number]
export type GovernanceWriteTool = (typeof GOVERNANCE_WRITE_TOOLS)[number]
export type JiraWriteTool = (typeof JIRA_WRITE_TOOLS)[number]
export type TaskJiraWriteTool = (typeof TASK_JIRA_WRITE_TOOLS)[number]
export type CompositeReadTool = (typeof COMPOSITE_READ_TOOLS)[number]
export type AdminReadTool = (typeof ADMIN_READ_TOOLS)[number]

type McpToolName =
  | KnowledgeReadTool
  | TaskReadTool
  | CalendarReadTool
  | TaskWriteTool
  | CalendarWriteTool
  | GovernanceReadTool
  | IntegrationReadTool
  | GovernanceWriteTool
  | JiraWriteTool
  | TaskJiraWriteTool
  | CompositeReadTool
  | AdminReadTool
  | (typeof PROMPT_HUB_TOOLS)[number]
  | (typeof EKOS_READ_TOOLS)[number]
  | (typeof INBOX_READ_TOOLS)[number]
  | (typeof AGENT_OPERATION_CORE)[number]
  | (typeof WIKI_WRITE_TOOLS)[number]

const PROJECT_MANAGER_COMPOSITES = ['analyze_project_context', 'project_status_report'] as const satisfies readonly CompositeReadTool[]

const PROJECT_MANAGER_TOOLS = [
  ...TASK_READ_TOOLS,
  ...CALENDAR_READ_TOOLS,
  ...AGENT_OPERATION_CORE,
  ...TASK_WRITE_TOOLS,
  ...CALENDAR_WRITE_TOOLS,
  ...INTEGRATION_READ_TOOLS,
  ...TASK_JIRA_WRITE_TOOLS,
  ...PROJECT_MANAGER_COMPOSITES,
] as const

const PROFILE_TOOLS = {
  KnowledgeReader: [...KNOWLEDGE_READ_TOOLS, ...PROMPT_HUB_TOOLS, ...EKOS_READ_TOOLS, ...INBOX_READ_TOOLS, ...PHASE_9_COMPOSITE_TOOLS],
  KnowledgeEditor: [
    ...KNOWLEDGE_READ_TOOLS,
    ...PROMPT_HUB_TOOLS,
    ...EKOS_READ_TOOLS,
    ...INBOX_READ_TOOLS,
    ...PHASE_9_COMPOSITE_TOOLS,
    ...AGENT_WRITE_TOOLS,
    ...GOVERNANCE_WRITE_TOOLS,
    'page_knowledge_quality',
  ],
  DeveloperAgent: [
    ...KNOWLEDGE_READ_TOOLS,
    ...PROMPT_HUB_TOOLS,
    ...EKOS_READ_TOOLS,
    ...INBOX_READ_TOOLS,
    ...INTEGRATION_READ_TOOLS,
    ...AGENT_OPERATION_CORE,
    ...JIRA_WRITE_TOOLS,
    'doc_vs_jira_coverage',
    'get_page_ekos_context',
    'get_page_prompt_context',
  ],
  ProjectManager: [
    ...PROJECT_MANAGER_TOOLS,
    ...PROMPT_HUB_TOOLS,
    'get_page_custom_fields',
    'list_saved_searches',
    ...INBOX_READ_TOOLS,
    'get_my_day_context',
  ],
  GovernanceAgent: [
    ...KNOWLEDGE_READ_TOOLS,
    ...GOVERNANCE_READ_TOOLS,
    ...INTEGRATION_READ_TOOLS,
    ...PROMPT_HUB_TOOLS,
    ...EKOS_READ_TOOLS,
    ...INBOX_READ_TOOLS,
    ...AGENT_OPERATION_CORE,
    ...GOVERNANCE_WRITE_TOOLS,
    'review_knowledge_quality',
    'doc_vs_jira_coverage',
    'missing_knowledge_links',
    'page_knowledge_quality',
    'batch_review_due_knowledge_quality',
    'get_page_ekos_context',
    'get_page_prompt_context',
  ],
  AdminAgent: [...KNOWLEDGE_READ_TOOLS, ...GOVERNANCE_READ_TOOLS, ...ADMIN_READ_TOOLS, ...PROMPT_HUB_TOOLS],
} as const satisfies Record<McpProfile, readonly McpToolName[]>

export function toolsForProfile(profile: McpProfile): Set<string> {
  const tools = PROFILE_TOOLS[profile as keyof typeof PROFILE_TOOLS] ?? KNOWLEDGE_READ_TOOLS
  return new Set(tools as readonly string[])
}