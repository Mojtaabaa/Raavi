# D5 — Unified native + external list filters (Stage D)

## Delivered

- `GET /spaces/{key}/tasks/inbox` and `GET /tasks/mine/inbox` with `sourceKind=Native|Jira|All` and existing `status` filters.
- `ITaskExternalListReader` + `TaskInboxService` (Jira rows from `TaskIssueLinks`; native via `TaskService`).
- List layout **Source** filter in `TasksView` (board/timeline/workload stay native-only).

## Verification

- `TaskInboxTests.Inbox_merges_native_tasks_and_linked_jira_issues`
- `TaskInboxService.IsJiraDone` heuristic for Open/Done on Jira snapshots

## Stage D

Complete after D5 (D1–D5).