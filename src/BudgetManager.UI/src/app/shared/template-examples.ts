import { Injectable, inject } from '@angular/core';
import { UiState } from './ui-state';

type Examples = Record<string, number>;

const parse = (raw: unknown): Examples | undefined => {
  if (typeof raw !== 'object' || raw === null || Array.isArray(raw)) return undefined;
  return Object.fromEntries(
    Object.entries(raw).filter(([, v]) => typeof v === 'number' && Number.isFinite(v)),
  ) as Examples;
};

/** The amount each allocation template's editor runs through its steps, kept in the browser by template id. */
@Injectable({ providedIn: 'root' })
export class TemplateExamples {
  private readonly state = inject(UiState).persisted<Examples>('templateExamples', {}, parse);

  get(id: string): number | null {
    return this.state()[id] ?? null;
  }

  set(id: string, value: number | null): void {
    this.state.update((all) => {
      const next = { ...all };
      if (value === null) delete next[id];
      else next[id] = value;
      return next;
    });
  }
}
