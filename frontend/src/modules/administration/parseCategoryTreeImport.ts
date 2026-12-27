/** One line in a bulk category import (indent = tree depth). */
export interface CategoryImportLine {
  name: string
  level: number
}

const TAB = '  '

/** Count leading spaces/tabs; tabs count as one indent level. */
export function leadingIndentUnits(line: string, indentWidth = 2): number {
  let units = 0
  let spaces = 0
  for (const ch of line) {
    if (ch === '\t') {
      units += 1
      spaces = 0
    } else if (ch === ' ') {
      spaces += 1
      if (spaces >= indentWidth) {
        units += 1
        spaces -= indentWidth
      }
    } else {
      break
    }
  }

  return units
}

/**
 * Parse indented plain text: each line is a category name; deeper indent than the previous line makes it a child.
 * Blank lines skipped. First line must be level 0.
 */
export function parseCategoryTreeImport(text: string, indentWidth = 2): CategoryImportLine[] {
  const raw = text.split(/\r?\n/)
  const result: CategoryImportLine[] = []
  let lastLevel = -1
  for (const row of raw) {
    const trimmed = row.trim()
    if (!trimmed) continue
    const level = leadingIndentUnits(row, indentWidth)
    if (result.length === 0 && level !== 0) {
      throw new Error('category_import_first_root')
    }

    if (level > lastLevel + 1) {
      throw new Error('category_import_skip_level')
    }

    result.push({ name: trimmed, level })
    lastLevel = level
  }

  return result
}

export const CATEGORY_IMPORT_SAMPLE = `${'پروژه‌ها'}\n${TAB}توسعه\n${TAB}${TAB}باگ\n${TAB}پشتیبانی\n${TAB}${TAB}تیکت مشتری`