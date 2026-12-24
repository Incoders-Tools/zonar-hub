/** One sort criterion: same shape as the filter panel's `SortRule`. */
export interface RowSortRule {
  field: string;
  dir: 'asc' | 'desc';
}

function isEmpty(value: unknown): boolean {
  return value === null || value === undefined || (typeof value === 'string' && value.trim() === '');
}

/**
 * Client-side order of the rows a screen already has (a server page, a local list): every rule in turn, the next one
 * breaking ties. Text compares in the locale ignoring case and accents, numbers by value (ISO dates sort as text,
 * which is chronological); empty values go last in both directions; equal rows keep their order.
 */
export function sortRows<T extends Record<string, unknown>>(rows: readonly T[], rules: readonly RowSortRule[], locale: string): T[] {
  const copy = [...rows];
  if (rules.length === 0) return copy;
  const collator = new Intl.Collator(locale, { sensitivity: 'base', numeric: true });
  return copy.sort((a, b) => {
    for (const rule of rules) {
      const left = a[rule.field];
      const right = b[rule.field];
      const leftEmpty = isEmpty(left);
      const rightEmpty = isEmpty(right);
      if (leftEmpty || rightEmpty) {
        if (leftEmpty !== rightEmpty) return leftEmpty ? 1 : -1;
        continue;
      }
      const compared = typeof left === 'number' && typeof right === 'number'
        ? left - right
        : collator.compare(String(left), String(right));
      if (compared !== 0) return rule.dir === 'asc' ? compared : -compared;
    }
    return 0;
  });
}
