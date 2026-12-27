# AI Handoff

Client-side workflow: prepare text → open external AI website in a new tab → copy to clipboard. **No** API keys, **no** automatic submission, **no** server-side logging of transferred content.

## Module layout

| Layer | Location |
|---|---|
| Provider storage (tenant + installation defaults) | `Raavi.AI/Handoff`, schema `ai.HandoffProviders` |
| User preferences | `ai.HandoffUserPreferences` |
| API | `/api/v1/handoff/*` (see `HandoffEndpoints.cs`, `docs/api/HANDOFF_API.md`) |
| Frontend service | `frontend/src/modules/handoff/` |
| Public import | `@/modules/handoff` (`index.ts`) |

## Configuration

- Installation: `Raavi:Handoff:DefaultProviders`, `Raavi:Handoff:MaxContentLength` in `sandbox/config` and `sandbox-defaults/config`.
- Workspace admin: **Administration → AI Handoff destinations** (`/admin/handoff-providers`) — merged list (install + workspace); drag reorder via `PUT /admin/providers/reorder`; delete requires confirmation.
- Tenant rows override installation defaults with the same internal `Name`.

## Integrating another feature module

```ts
import {
  AiHandoffDialog,
  docToPlainText,
  docFragmentToPlainText,
  taskToHandoffText,
  searchHitsToHandoffText,
  beginHandoffTab,
  completeHandoffTransfer,
} from '@/modules/handoff'
```

Supply `getContent(mode)` and enforce your own authorization before opening the dialog.

### Surfaces (current)

| Surface | Modes / content |
|---|---|
| Page edit | selection, **block** (top-level node at cursor), page, custom |
| Page view | selection, page, custom |
| Comments | comment body (custom) |
| Page tasks panel / Tasks list | `taskToHandoffText` |
| Smart search | hit list or ask answer + sources |
| Whiteboard | selected elements or full board text |
| Space database | visible table rows (TSV) |
| Slide deck | current slide or full deck (incl. speaker notes) |
| Task editor | task comments (rich text → plain) |
| Calendar event | event dialog (title, schedule, location, attendees, description) |
| Calendar range | visible occurrences in the current view (toolbar) |
| Blog post | post title, author, date, body text |
| Blog list | loaded post summaries in the space |

`RaaviEditor.getActiveBlockPlainText()` resolves the top-level block for handoff. Block mode uses Prompt Hub context `section`.

**Page view:** `docToPlainText(page.body)` first; if empty, `DocumentBody` exposes `getPlainText()` from the read-only editor (`getDocumentPlainText()`).

## Prompt Hub in the handoff dialog

The library dropdown lists only prompts whose declared contexts are supported for the current surface (`handoffPromptFilter.ts`):

| Context | Handoff use |
|---|---|
| `page` | Full page text + `page.*` variables |
| `selection` | When the user selected text |
| `section` | Block at cursor (edit surfaces) |
| `space` | When `spaceKey` is available |
| `generic` | Free-form instructions; `context.text` is the prepared body |

**Excluded:** `jira-issue`, `jira-project`, `templar-report`, `pages` (need connectors or data Handoff does not supply).

Render uses `resolveHandoffPromptKind()` and the same rules as `PagePromptsDialog` for `POST /prompts/{id}/render`. Draft prompts are not listed.

## Browser constraints

- Call `beginHandoffTab` synchronously inside the user click handler, then `await completeHandoffTransfer` (no extra `await` before clipboard — config is preloaded when the dialog opens).
- Clipboard: `tryExecCommandCopy` in the same click stack, then `navigator.clipboard.writeText` fallback; manual-copy UI if both fail.
- Clipboard requires a secure context; failures show manual-copy fallback.
- Popup blockers: user must allow new tabs for the Raavi origin.

UI i18n: dialog title `handoff.dialogTitle` (not the legacy `handoff.title` product name).

## Tests

- Backend: `cd backend && dotnet test Raavi.slnx --filter FullyQualifiedName~AiHandoff`
- Frontend: `cd frontend && npm test -- handoff` (covers `handoff-content`, `handoff-clipboard`, `handoff-service`, `handoff-transfer`, `handoff-prompt-filter`)

## Security

- Only http(s) `BaseUrl` values are accepted.
- Listing providers requires authentication; admin CRUD requires tenant administrator.
- Content is prepared entirely in the browser; preferences updates never include body text.