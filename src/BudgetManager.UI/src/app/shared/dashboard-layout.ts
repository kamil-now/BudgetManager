export type PanelName = 'accounts' | 'funds' | 'transactions' | 'investments';

export const PANELS: readonly PanelName[] = ['accounts', 'funds', 'transactions'];

export interface DashboardPanel {
  name: PanelName;
  height: number;
  /** The account of an investments panel; the other panels have none. */
  accountId?: string;
}

export interface DashboardColumn {
  width: number;
  panels: DashboardPanel[];
}

/** Columns from left to right, each a stack of panels; widths and heights are percents adding up to 100. */
export interface DashboardLayout {
  columns: DashboardColumn[];
}

/** Match Constants.MaxDashboardColumns and MinDashboardPercent in the API. */
export const MAX_DASHBOARD_COLUMNS = 3;
export const MIN_DASHBOARD_PERCENT = 10;
const MAX_COLUMN_PANELS = 100 / MIN_DASHBOARD_PERCENT;
/** The width of a new column of investments cards when there is no column of accounts and funds to copy. */
const NEW_COLUMN_PERCENT = 25;

export const DEFAULT_DASHBOARD: DashboardLayout = {
  columns: [
    {
      width: 25,
      panels: [
        { name: 'accounts', height: 40 },
        { name: 'funds', height: 60 },
      ],
    },
    { width: 75, panels: [{ name: 'transactions', height: 100 }] },
  ],
};

/** Where a dragged panel lands: at index in a column (its final place, as CDK reports it), or in a new column at index. */
export type DropTarget = { column: number; index: number } | { newColumn: number };

/** The data of a panel drop list: a column, or a new column list that opens a new column. */
export type PanelList = { column: number } | { newColumn: number };

export function normalizeDashboard(value: unknown): DashboardLayout {
  const columns = (value as Partial<DashboardLayout> | null)?.columns;
  if (!Array.isArray(columns) || columns.length < 1 || columns.length > MAX_DASHBOARD_COLUMNS) {
    return DEFAULT_DASHBOARD;
  }
  const sized =
    validShares(columns.map((c) => c?.width)) &&
    columns.every((c) => Array.isArray(c.panels) && validShares(c.panels.map((p) => p?.height)));
  const names = sized ? columns.flatMap((c) => c.panels.map((p) => p.name)) : [];
  const fixed: PanelName[] = names.filter((n) => n !== 'investments');
  const complete = fixed.length === PANELS.length && PANELS.every((p) => fixed.includes(p));
  if (!complete) return DEFAULT_DASHBOARD;
  /* The API sends a null account for the other panels, which would differ from the default layout. */
  return {
    columns: columns.map((c) => ({
      width: c.width,
      panels: c.panels.map(({ name, height, accountId }) =>
        accountId ? { name, height, accountId } : { name, height },
      ),
    })),
  };
}

/** Moves the boundary after item `index` so the items up to it take `percent` of the whole. */
export function resizeShares(shares: readonly number[], index: number, percent: number): number[] {
  const before = shares.slice(0, index).reduce((sum, s) => sum + s, 0);
  const pair = shares[index] + shares[index + 1];
  const first = Math.min(
    pair - MIN_DASHBOARD_PERCENT,
    Math.max(MIN_DASHBOARD_PERCENT, Math.round(percent - before)),
  );
  const next = [...shares];
  next[index] = first;
  next[index + 1] = pair - first;
  return next;
}

/** Tells the panels apart: there is one investments panel per account. */
export function panelKey(panel: DashboardPanel): string {
  return panel.accountId ?? panel.name;
}

/** The layout with an investments panel for exactly these accounts. */
export function withCards(layout: DashboardLayout, accountIds: readonly string[]): DashboardLayout {
  let columns = layout.columns.map((c) => {
    const panels = c.panels.filter((p) => !p.accountId || accountIds.includes(p.accountId));
    return panels.length === c.panels.length ? c : { ...c, panels: withHeights(panels) };
  });
  if (columns.some((c) => c.panels.length === 0)) columns = withWidths(columns.filter((c) => c.panels.length > 0));

  const shown = columns.flatMap((c) => c.panels.map(panelKey));
  for (const accountId of accountIds.filter((id) => !shown.includes(id))) {
    columns = addCard(columns, accountId);
  }
  return { columns };
}

/** The layout with the cards of the hidden accounts back where the saved layout has them; a card without room stays out. */
export function withHiddenCards(
  layout: DashboardLayout,
  saved: DashboardLayout,
  hidden: readonly string[],
): DashboardLayout {
  const isShown = (p: DashboardPanel) => !p.accountId || !hidden.includes(p.accountId);
  return saved.columns
    .flatMap((column) => column.panels.filter((p) => !isShown(p)).map((card) => ({ column, card })))
    .reduce(({ columns }, { column, card }) => {
      const place = placeBeside(columns, column.panels, card);
      if (place) {
        const target = columns[place.column];
        if (target.panels.length >= MAX_COLUMN_PANELS) return { columns };
        const share = restoredShare(column.panels, card, isShown, (p) => p.height);
        const panels = withHeights(
          insertScaled(target.panels, place.index, card, share, (p) => p.height, (p, height) => ({ ...p, height })),
        );
        return { columns: columns.map((c) => (c === target ? { ...c, panels } : c)) };
      }
      if (columns.length >= MAX_DASHBOARD_COLUMNS) return { columns };
      const share = restoredShare(saved.columns, column, (c) => c.panels.some(isShown), (c) => c.width);
      const added = { width: 0, panels: [{ ...card, height: 100 }] };
      return {
        columns: withWidths(
          insertScaled(columns, saved.columns.indexOf(column), added, share, (c) => c.width, (c, width) => ({ ...c, width })),
        ),
      };
    }, layout);
}

export function movePanel(layout: DashboardLayout, key: string, target: DropTarget): DashboardLayout {
  const from = layout.columns.findIndex((c) => c.panels.some((p) => panelKey(p) === key));
  let columns = layout.columns.map((c) => ({ ...c, panels: [...c.panels] }));
  const source = columns[from];
  const at = source.panels.findIndex((p) => panelKey(p) === key);

  if ('newColumn' in target) {
    const stays = target.newColumn === from || target.newColumn === from + 1;
    if (source.panels.length === 1 && stays) return layout;
    const [moved] = source.panels.splice(at, 1);
    columns.splice(target.newColumn, 0, { width: 0, panels: [{ ...moved, height: 100 }] });
  } else {
    if (target.column === from && target.index === at) return layout;
    if (target.column !== from && columns[target.column].panels.length >= MAX_COLUMN_PANELS) return layout;
    const [moved] = source.panels.splice(at, 1);
    const height = target.column === from ? moved.height : 0;
    columns[target.column].panels.splice(target.index, 0, { ...moved, height });
  }

  columns = columns.filter((c) => c.panels.length > 0);
  for (const column of columns) {
    column.panels = withHeights(column.panels);
  }
  return { columns: withWidths(columns) };
}

/* Next to the other investments cards, else under the right-hand one of three columns, else in a new column on the right. A column without room passes the card to the one with the fewest panels; with three full columns it is not shown. */
function addCard(columns: DashboardColumn[], accountId: string): DashboardColumn[] {
  const card: DashboardPanel = { name: 'investments', height: 0, accountId };
  const cards = columns.filter((c) => c.panels.some((p) => p.name === 'investments'));
  const preferred = cards.length > 0 ? cards : columns.length === MAX_DASHBOARD_COLUMNS ? columns.slice(-1) : [];
  const hasRoom = (c: DashboardColumn) => c.panels.length < MAX_COLUMN_PANELS;
  const fewest = [...columns].sort((a, b) => a.panels.length - b.panels.length)[0];
  const target = [...preferred].reverse().find(hasRoom) ?? (preferred.length > 0 && hasRoom(fewest) ? fewest : undefined);
  if (target) {
    return columns.map((c) => (c === target ? { ...c, panels: withHeights([...c.panels, card]) } : c));
  }
  if (columns.length === MAX_DASHBOARD_COLUMNS) return columns;

  const widest = columns.reduce((a, b) => (b.width > a.width ? b : a));
  const lists = columns.find((c) => ['accounts', 'funds'].every((n) => c.panels.some((p) => p.name === n)));
  const width = Math.min(columns.length > 1 && lists ? lists.width : NEW_COLUMN_PERCENT, Math.floor(widest.width / 2));
  return [
    ...columns.map((c) => (c === widest ? { ...c, width: c.width - width } : c)),
    { width, panels: [{ ...card, height: 100 }] },
  ];
}

/* Beside the nearest panel of its saved column that the layout has, wherever that one is now: after one before the card, else before one after it. */
function placeBeside(
  columns: DashboardColumn[],
  saved: DashboardPanel[],
  card: DashboardPanel,
): { column: number; index: number } | null {
  const at = saved.indexOf(card);
  for (const neighbour of [...saved.slice(0, at).reverse(), ...saved.slice(at + 1)]) {
    for (const [column, { panels }] of columns.entries()) {
      const found = panels.findIndex((p) => panelKey(p) === panelKey(neighbour));
      if (found >= 0) return { column, index: saved.indexOf(neighbour) < at ? found + 1 : found };
    }
  }
  return null;
}

/* The percent `item` had among the shown items and the hidden ones up to it. */
function restoredShare<T>(items: T[], item: T, isShown: (item: T) => boolean, get: (item: T) => number): number {
  const at = items.indexOf(item);
  const total = items.filter((i, n) => n <= at || isShown(i)).reduce((sum, i) => sum + get(i), 0);
  return (get(item) * 100) / total;
}

/* The others are scaled down to make room for the share of the inserted item. */
function insertScaled<T>(
  items: T[],
  index: number,
  item: T,
  share: number,
  get: (item: T) => number,
  set: (item: T, share: number) => T,
): T[] {
  const scaled = items.map((i) => set(i, (get(i) * (100 - share)) / 100));
  scaled.splice(index, 0, set(item, share));
  return scaled;
}

function withHeights(panels: DashboardPanel[]): DashboardPanel[] {
  return withShares(panels, (p) => p.height, (p, height) => ({ ...p, height }));
}

function withWidths(columns: DashboardColumn[]): DashboardColumn[] {
  return withShares(columns, (c) => c.width, (c, width) => ({ ...c, width }));
}

/* Items with share 0 are new and get an equal part; the others keep their proportions in what is left. Everyone then gets the minimum, the rest is divided by what each part has above it, and the rounding goes to the largest fractions. */
function withShares<T>(items: T[], get: (item: T) => number, set: (item: T, share: number) => T): T[] {
  const added = items.filter((i) => get(i) === 0).length;
  const kept = items.reduce((sum, i) => sum + get(i), 0);
  const free = 100 - (added * 100) / items.length;
  const parts = items.map((i) => (get(i) === 0 ? 100 / items.length : (get(i) / kept) * free));
  const above = parts.map((p) => Math.max(0, p - MIN_DASHBOARD_PERCENT));
  const total = above.reduce((sum, a) => sum + a, 0);
  const rest = 100 - items.length * MIN_DASHBOARD_PERCENT;
  /* Cut to six decimals, so that a whole share is not floored to one less. */
  const exact = above.map((a) => Number((MIN_DASHBOARD_PERCENT + (total && (a / total) * rest)).toFixed(6)));
  const shares = exact.map(Math.floor);
  const byFraction = exact.map((_, n) => n).sort((a, b) => (exact[b] % 1) - (exact[a] % 1));
  for (const n of byFraction.slice(0, 100 - shares.reduce((sum, s) => sum + s, 0))) shares[n]++;
  return items.map((i, n) => set(i, shares[n]));
}

function validShares(shares: readonly unknown[]): boolean {
  return (
    shares.length > 0 &&
    shares.every((s) => Number.isInteger(s) && (s as number) >= MIN_DASHBOARD_PERCENT) &&
    shares.reduce<number>((sum, s) => sum + (s as number), 0) === 100
  );
}
