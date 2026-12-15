export type PanelName = 'accounts' | 'budgets' | 'transactions';

export const PANELS: readonly PanelName[] = ['accounts', 'budgets', 'transactions'];

export interface DashboardPanel {
  name: PanelName;
  height: number;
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

export const DEFAULT_DASHBOARD: DashboardLayout = {
  columns: [
    {
      width: 25,
      panels: [
        { name: 'accounts', height: 40 },
        { name: 'budgets', height: 60 },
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
  const complete = names.length === PANELS.length && PANELS.every((p) => names.includes(p));
  return complete ? (value as DashboardLayout) : DEFAULT_DASHBOARD;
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

export function movePanel(layout: DashboardLayout, name: PanelName, target: DropTarget): DashboardLayout {
  const from = layout.columns.findIndex((c) => c.panels.some((p) => p.name === name));
  let columns = layout.columns.map((c) => ({ ...c, panels: [...c.panels] }));
  const source = columns[from];
  const at = source.panels.findIndex((p) => p.name === name);

  if ('newColumn' in target) {
    const stays = target.newColumn === from || target.newColumn === from + 1;
    if (source.panels.length === 1 && stays) return layout;
    source.panels.splice(at, 1);
    columns.splice(target.newColumn, 0, { width: 0, panels: [{ name, height: 100 }] });
  } else {
    if (target.column === from && target.index === at) return layout;
    const [moved] = source.panels.splice(at, 1);
    const height = target.column === from ? moved.height : 0;
    columns[target.column].panels.splice(target.index, 0, { name, height });
  }

  columns = columns.filter((c) => c.panels.length > 0);
  for (const column of columns) {
    column.panels = withShares(column.panels, (p) => p.height, (p, height) => ({ ...p, height }));
  }
  return { columns: withShares(columns, (c) => c.width, (c, width) => ({ ...c, width })) };
}

/* Items with share 0 are new and get an equal part; the others keep their proportions in what is left,
then every share is raised to the minimum and the rounding is settled on the largest. */
function withShares<T>(items: T[], get: (item: T) => number, set: (item: T, share: number) => T): T[] {
  const added = items.filter((i) => get(i) === 0).length;
  const kept = items.reduce((sum, i) => sum + get(i), 0);
  const free = 100 - (added * 100) / items.length;
  const shares = items.map((i) => (get(i) === 0 ? 100 / items.length : (get(i) / kept) * free));
  const rounded = shares.map((s) => Math.max(MIN_DASHBOARD_PERCENT, Math.round(s)));
  const largest = rounded.indexOf(Math.max(...rounded));
  rounded[largest] += 100 - rounded.reduce((sum, s) => sum + s, 0);
  return items.map((i, n) => set(i, rounded[n]));
}

function validShares(shares: readonly unknown[]): boolean {
  return (
    shares.length > 0 &&
    shares.every((s) => Number.isInteger(s) && (s as number) >= MIN_DASHBOARD_PERCENT) &&
    shares.reduce<number>((sum, s) => sum + (s as number), 0) === 100
  );
}
