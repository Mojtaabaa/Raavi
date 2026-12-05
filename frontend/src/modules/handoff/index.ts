export type { HandoffContentType } from './services/contentPrep'
export {
  docToPlainText,
  docFragmentToPlainText,
  combineHandoffText,
  taskToHandoffText,
  calendarEventToHandoffText,
  calendarOccurrencesToHandoffText,
  blogPostToHandoffText,
  blogPostListToHandoffText,
  searchHitsToHandoffText,
  askAnswerToHandoffText,
  whiteboardToHandoffText,
  databaseTableToHandoffText,
  slideToHandoffText,
  slidesDeckToHandoffText,
} from './services/contentPrep'
export type { HandoffTransferInput, HandoffTransferResult } from './services/handoffService'
export {
  beginHandoffTab,
  buildHandoffPayload,
  completeHandoffTransfer,
  loadHandoffProviders,
  resolveDefaultProvider,
  ensureHandoffConfig,
} from './services/handoffService'
export { default as AiHandoffDialog } from './components/AiHandoffDialog.vue'