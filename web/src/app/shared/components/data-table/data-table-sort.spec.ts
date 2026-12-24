import { sortRows } from './data-table-sort';

describe('sortRows', () => {
  const rows = [
    { id: '1', name: 'Óscar', club: 'B', birthDate: '1990-05-01', level: 10 },
    { id: '2', name: 'ana', club: '', birthDate: '1985-01-20', level: 2 },
    { id: '3', name: 'Bruno', club: 'A', birthDate: '', level: 2 },
    { id: '4', name: 'Ana', club: 'B', birthDate: '2001-12-31', level: null }
  ];
  const ids = (sorted: { id: string }[]) => sorted.map(row => row.id);

  it('returns the rows in their original order without rules, as a new array', () => {
    const sorted = sortRows(rows, [], 'es');
    expect(ids(sorted)).toEqual(['1', '2', '3', '4']);
    expect(sorted).not.toBe(rows);
  });

  it('orders text ignoring case and accents in the locale, keeping ties in their original order', () => {
    expect(ids(sortRows(rows, [{ field: 'name', dir: 'asc' }], 'es'))).toEqual(['2', '4', '3', '1']);
    expect(ids(sortRows(rows, [{ field: 'name', dir: 'desc' }], 'es'))).toEqual(['1', '3', '2', '4']);
  });

  it('breaks ties with the next rule', () => {
    expect(ids(sortRows(rows, [{ field: 'club', dir: 'asc' }, { field: 'name', dir: 'desc' }], 'es')))
      .toEqual(['3', '1', '4', '2']);
  });

  it('orders numbers by value and ISO dates chronologically', () => {
    expect(ids(sortRows(rows, [{ field: 'level', dir: 'desc' }], 'es'))).toEqual(['1', '2', '3', '4']);
    expect(ids(sortRows(rows, [{ field: 'birthDate', dir: 'asc' }], 'es'))).toEqual(['2', '1', '4', '3']);
  });

  it('keeps empty values last in both directions', () => {
    expect(ids(sortRows(rows, [{ field: 'club', dir: 'asc' }], 'es')).at(-1)).toBe('2');
    expect(ids(sortRows(rows, [{ field: 'club', dir: 'desc' }], 'es')).at(-1)).toBe('2');
    expect(ids(sortRows(rows, [{ field: 'level', dir: 'asc' }], 'es')).at(-1)).toBe('4');
  });
});
