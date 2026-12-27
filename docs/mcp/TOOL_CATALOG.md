# Tool catalog

Conventions: `read` tools run in Phase 1 when marked **P1**; `write` tools require **P2** approval. Result default cap: 50 items (configurable per profile).

## Knowledge (Phase 1)

| Tool | Class | Phase | REST / service |
|------|-------|-------|----------------|
| `search_pages` | read | P1 | `GET /ai/search?q=&space=&take=` |
| `ask_raavi` | read | P1 | `POST /ai/ask` |
| `get_page` | read | P1 | `GET /content/{id}` |
| `get_page_summary` | read | P1 | `POST /ai/pages/{id}/summary` |
| `get_space_info` | read | P1 | `GET /spaces/{key}` |
| `get_page_tree` | read | P1 | `GET /spaces/{key}/tree?parentId=` |
| `get_related_pages` | read | P1 | `GET /content/{id}/relationships` |
| `get_page_history` | read | P1 | `GET /content/{id}/versions` |
| `compare_page_versions` | read | P1 | `GET /content/{id}/diff?from=&to=` |
| `prepare_agent_operation` | write | P2 | `POST /agent-operations/prepare` |
| `get_agent_operation` | write | P2 | `GET /agent-operations/{id}` |
| `commit_agent_operation` | write | P2 | `POST /agent-operations/{id}/commit` |
| `cancel_agent_operation` | write | P2 | `POST /agent-operations/{id}/cancel` |
| `create_page` | write | P2 | prepare `wiki.page.create` |
| `update_page` | write | P2 | prepare `wiki.page.update` |
| `move_page` | write | P2 | prepare `wiki.page.move` |
| `add_page_label` | write | P2 | prepare `wiki.page.label.add` |
| `append_to_page` | write | **8b** | prepare `wiki.page.append` (plain text at end) |
| `set_page_custom_fields` | write | **8** | prepare `wiki.page.custom_fields.set` |
| `add_page_comment` | write | **8** | prepare `wiki.page.comment.add` |
| `publish_page` | write | **10** | prepare `wiki.page.publish` |
| `set_page_restrictions` | write | **10** | prepare `wiki.page.restrictions.set` |

## Prompt Hub (Phase 7a — read)

| Tool | Class | REST |
|------|-------|------|
| `list_prompts` | read | `GET /prompts?scope=&status=Published` |
| `get_prompt` | read | `GET /prompts/{id}` |
| `render_prompt` | read | `POST /prompts/{id}/render` (preview text; no AI execute) |

## EKOS reads (Phase 7b)

| Tool | Class | REST |
|------|-------|------|
| `list_knowledge_records` | read | `GET /knowledge-records?kind=` |
| `get_knowledge_graph` | read | `GET /content/{id}/graph` |
| `get_page_custom_fields` | read | `GET /content/{id}/custom-fields` |
| `list_saved_searches` | read | `GET /me/saved-searches` |

## Inbox / My Day (Phase 7c — read)

| Tool | REST |
|------|------|
| `get_my_captures` | `GET /me/captures` |
| `list_notifications` | `GET /notifications` |
| `get_recent_pages` | `GET /me/recent-pages` |

## Tasks (Phase 3a — read)

| Tool | Class | Phase | REST |
|------|-------|-------|------|
| `search_tasks` | read | P3a | `GET /spaces/{key}/tasks/board` |
| `get_task` | read | P3a | `GET /tasks/{id}` |
| `get_my_tasks` | read | P3a | `GET /tasks/mine`, `/tasks/mine/inbox` |
| `get_task_subtasks` | read | P3a | `GET /tasks/{id}/children` |
| `get_task_dependencies` | read | P3a | `GET /tasks/{id}/dependencies` |
| `get_task_time_entries` | read | P3a | `GET /tasks/{id}/time` |
| `get_task_workload` | read | P3a | `GET /spaces/{key}/workload` |
| `prepare_agent_operation` / `commit_agent_operation` / … | write | P3b | Agent operations API (ProjectManager) |
| `create_task` | write | P3b | prepare `task.create` |
| `update_task` | write | P3b | prepare `task.update` |
| `assign_task` | write | P3b | prepare `task.assign` |
| `change_task_status` | write | P3b | prepare `task.transition` |
| `add_task_comment` | write | P3b | prepare `task.comment.add` |
| `log_task_time` | write | P3b | prepare `task.time.log` |

## Calendar (Phase 3a — read)

| Tool | Class | Phase | REST |
|------|-------|-------|------|
| `get_calendar_events` | read | P3a | `GET /calendar/occurrences`, `/spaces/{key}/calendar/occurrences` |
| `get_my_schedule` | read | P3a | `GET /calendar/preferences` + occurrences |
| `get_meeting_details` | read | P3a | `GET /calendar/events/{id}` |
| `check_availability` | read | P3a | `POST /calendar/scheduling-assistant` |
| `create_calendar_event` | write | P3c | prepare `calendar.event.create` |
| `update_calendar_event` | write | P3c | prepare `calendar.event.update` |
| `cancel_calendar_event` | write | P3c | prepare `calendar.event.cancel` |

## Governance (Phase 4a — read)

| Tool | Class | Phase | REST |
|------|-------|-------|------|
| `get_knowledge_maintenance` | read | P4a | `GET /admin/knowledge-maintenance` (tenant admin) |
| `get_content_review_due` | read | P4a | `GET /content/review-due` |
| `get_page_governance` | read | P4a | `GET /content/{id}` → `governance` |
| `get_related_pages` | read | P1 | already on KnowledgeReader / GovernanceAgent |

| `create_knowledge_relation` | write | **4b.1** | prepare `content.relationship.create` |
| `remove_knowledge_relation` | write | **4b.1** | prepare `content.relationship.remove` |
| `update_page_governance` | write | **4b.1** | prepare `content.governance.update` |

## Integrations (Phase 4a — read)

| Tool | Class | Phase | REST |
|------|-------|-------|------|
| `list_issue_connectors` | read | P4a | `GET /integrations/issues/connectors` |
| `lookup_external_issue` | read | P4a | `GET /integrations/issues/lookup` |
| `search_jira_issues` | read | P4a | `GET /integrations/jira/connectors/{id}/search` |
| `get_page_jira_links` | read | P4a | `GET /pages/{pageId}/jira-links` |
| `link_jira_issue_to_page` | write | **4b.2** | prepare `jira.page.link` (DeveloperAgent) |
| `unlink_jira_issue_from_page` | write | **4b.2** | prepare `jira.page.unlink` |
| `create_jira_issue` | write | **4b.2** | prepare `jira.page.issue.create` |
| `link_jira_issue_to_task` | write | **4c** | prepare `jira.task.link` (ProjectManager) |
| `unlink_jira_issue_from_task` | write | **4c** | prepare `jira.task.unlink` |
| `create_jira_issue_for_task` | write | **4c** | prepare `jira.task.issue.create` |

**No** `get_templar_analytics` until provider implemented.

## Composites (Phase 5 — read-only)

Orchestrate multiple REST calls; return `partialErrors` when a slice is forbidden or a feature is off. **No** writes; no ADR-061 approval.

| Tool | Profile(s) | Building blocks |
|------|------------|-----------------|
| `analyze_project_context` | ProjectManager | space, page tree, task board, calendar window |
| `review_knowledge_quality` | GovernanceAgent | knowledge maintenance scan + review-due list |
| `project_status_report` | ProjectManager | task board, workload, optional page Jira links + AI summary |
| `doc_vs_jira_coverage` | GovernanceAgent, DeveloperAgent | page Jira links + Jira search → linked vs search keys |
| `missing_knowledge_links` | GovernanceAgent | maintenance near-duplicates + relationship lookups → link gaps |
| `page_knowledge_quality` | GovernanceAgent, KnowledgeEditor | single-page governance + relationship count |
| `batch_review_due_knowledge_quality` | GovernanceAgent | review-due list + capped `page_knowledge_quality` per page |
| `get_my_day_context` | KnowledgeReader, KnowledgeEditor, ProjectManager | captures + notifications + recent pages + task mine inbox |
| `get_page_ekos_context` | KnowledgeReader, KnowledgeEditor, DeveloperAgent, GovernanceAgent | page + fields + relationships + graph + Jira links (+ optional AI summary) |
| `get_page_prompt_context` | same | page + fields + `render_prompt` for a page-scoped template |

## Administration (Phase 6)

| Tool | Profile | REST |
|------|---------|------|
| `get_indexing_status` | AdminAgent | `GET /ai/index` |
| `get_platform_health` | AdminAgent | `GET /health/status` |
| `get_agent_operations_summary` | AdminAgent | `GET /admin/agent-operations/summary` |

**`get_indexing_status` response (camelCase JSON):** `pages`, `chunks`, `embeddedChunks`, `pagesToIndex`, `embeddingModel`, `embeddingsOn`, `lastIndexedAt`; plus active **tasks** in the smart-search index: `tasks`, `tasksToIndex`, `taskChunks`, `embeddedTaskChunks`, `lastTaskIndexedAt` (zeros when the Wiki module is not loaded). Related: `POST /ai/index/run`, `POST /ai/index/rebuild` (rebuild also clears task index rows and task chunks).

Member smart search: `GET /ai/search?q=&scope=all|pages|tasks&taskCategory={guid}&space=` — `taskCategory` filters tasks to a category subtree; `scope=tasks` skips page hits.

Never return secrets. UI: tenant **Administration → MCP agents**.

## Profiles (initial)

| Profile | Tools (subset) |
|---------|----------------|
| KnowledgeReader | search, ask, get_*, tree, history, compare, related |
| KnowledgeEditor | + write tools (P2) |
| ProjectManager | + tasks/calendar (P3) |
| DeveloperAgent | KnowledgeReader + issue lookup |
| GovernanceAgent | + maintenance, relationships |
| AdminAgent | + admin tools (disabled default) |