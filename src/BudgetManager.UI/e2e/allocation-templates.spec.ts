import { test, expect, Locator, Page } from '@playwright/test';
import { registerAndCreateLedger } from './helpers';

test.describe.configure({ mode: 'serial' });

test.describe('allocation templates', () => {
  let page: Page;
  const dialog = (): Locator => page.getByRole('dialog');
  const templates = (): Locator => dialog().getByRole('list', { name: 'Templates' })
    .getByRole('listitem');
  const row = (name: string): Locator =>
    templates().filter({ has: page.locator('.tpl-name', { hasText: name }) });
  const fundOf = (line: number): Locator =>
    dialog().getByLabel(`Fund ${line}`, { exact: true });
  const lineType = (line: number, type: 'Fixed' | 'Percent'): Locator =>
    dialog()
      .getByRole('group', { name: `Line ${line} type` })
      .getByRole('button', { name: type, exact: true });
  const amount = (line: number): Locator =>
    dialog().getByLabel(`Fund ${line} amount`, { exact: true });
  const percent = (line: number): Locator =>
    dialog().getByLabel(`Fund ${line} percent`, { exact: true });
  const takes = (line: number): Locator => dialog().locator('.takes')
    .nth(line - 1);
  const remainder = (line: number): Locator =>
    dialog().getByLabel(`Fund ${line} remainder`, { exact: true });
  const example = (): Locator => dialog().getByLabel('Example income', { exact: true });
  const addStep = (): Promise<void> =>
    dialog().getByRole('button', { name: 'Add step', exact: true })
      .click();
  const save = (): Promise<void> =>
    dialog().getByRole('button', { name: 'Save template', exact: true })
      .click();
  const cancel = (): Promise<void> =>
    dialog().getByRole('button', { name: 'Cancel', exact: true })
      .click();
  const edit = async (name: string): Promise<void> => {
    await dialog().getByRole('button', { name: `Edit ${name}`, exact: true })
      .click();
    await expect(dialog().getByRole('heading', { name: `Edit ${name}`, exact: true })).toBeVisible();
  };
  const closeList = async (): Promise<void> => {
    await cancel();
    await expect(dialog()).toBeHidden();
  };

  async function openList(): Promise<void> {
    await page.goto('/dashboard');
    await page
      .locator('section[aria-labelledby="h-budgets"]')
      .getByRole('button', { name: 'Allocation templates', exact: true })
      .click();
    await expect(dialog()).toBeVisible();
    await expect(row('Default')).toBeVisible();
  }

  test.beforeAll(async ({ browser }) => {
    page = await browser.newPage();
    await registerAndCreateLedger(page);
  });

  test.afterAll(async () => {
    await page.close();
  });

  test('lists the Default template with its minimum', async () => {
    await openList();

    await expect(templates()).toHaveCount(1);
    await expect(row('Default')).toContainText('Minimum 1,600.00');
    await closeList();
  });

  test('shows the steps of the Default template in the editor', async () => {
    await openList();
    await edit('Default');

    await expect(dialog().getByLabel('Name', { exact: true })).toHaveValue('Default');
    await expect(amount(1)).toHaveValue('800');
    await expect(amount(2)).toHaveValue('200');
    await expect(amount(3)).toHaveValue('600');
    await expect(percent(4)).toHaveValue('20');
    await expect(percent(5)).toHaveCount(0);
    await expect(fundOf(5).locator('option:checked')).toHaveText('Savings');
    await expect(example()).toHaveValue('3200');
    await cancel();
    await expect(row('Default')).toBeVisible();
    await closeList();
  });

  test('previews how a sample amount runs through the steps', async () => {
    await openList();
    await edit('Default');
    await example().fill('3000');

    await expect(takes(1)).toContainText('3,000.00 − 800.00 = 2,200.00');
    await expect(takes(4)).toContainText('1,400.00 × 20% = 280.00');
    await expect(remainder(5)).toHaveValue('1,120.00');
    await expect(dialog().locator('.takes')).toHaveCount(4);

    await dialog().getByRole('button', { name: 'Remove line 2', exact: true })
      .click();
    await expect(dialog().getByLabel('Fund 5 amount')).toHaveCount(0);
    await expect(takes(3)).toContainText('1,600.00 × 20% = 320.00');
    await expect(remainder(4)).toHaveValue('1,280.00');
    await cancel();
    await closeList();
  });

  test('saves an edited template and returns to the list', async () => {
    await openList();
    await edit('Default');
    await percent(4).fill('50');
    await example().fill('3000');
    await expect(takes(4)).toContainText('1,400.00 × 50% = 700.00');
    await expect(remainder(5)).toHaveValue('700.00');

    await save();
    await expect(row('Default')).toBeVisible();

    await edit('Default');
    await expect(percent(4)).toHaveValue('50');
    await expect(example()).toHaveValue('3000');
    await cancel();
    await closeList();
  });

  test('rejects an invalid percent', async () => {
    await openList();
    await edit('Default');
    await percent(4).fill('120');
    await expect(dialog().getByText('A percent must be above 0 and at most 100.')).toBeVisible();

    await save();
    await expect(dialog().getByRole('heading', { name: 'Edit Default', exact: true })).toBeVisible();
    await expect(dialog().getByRole('alert')).toBeVisible();
    await cancel();
    await closeList();
  });

  test('reorders the steps', async () => {
    await openList();
    await edit('Default');
    await expect(fundOf(1).locator('option:checked')).toHaveText('Rent');

    const rows = dialog().getByRole('list', { name: 'Steps', exact: true })
      .getByRole('listitem');
    await rows.nth(1).locator('.drag-handle')
      .dragTo(rows.nth(0), { steps: 10 });
    await expect(fundOf(1).locator('option:checked')).toHaveText('Utilities');
    await save();
    await expect(row('Default')).toBeVisible();

    await edit('Default');
    await expect(fundOf(1).locator('option:checked')).toHaveText('Utilities');
    await expect(fundOf(2).locator('option:checked')).toHaveText('Rent');
    await cancel();
    await closeList();
  });

  test('adds a second, named template', async () => {
    await openList();
    await dialog().getByRole('button', { name: 'New template', exact: true })
      .click();
    await dialog().getByLabel('Name', { exact: true })
      .fill('Dollar plan');

    await addStep();
    await fundOf(1).selectOption({ label: 'Food' });
    await amount(1).fill('100');
    await addStep();
    await fundOf(2).selectOption({ label: 'Food' });
    await lineType(2, 'Percent').click();
    await percent(2).fill('10');
    await fundOf(3).selectOption({ label: 'Food' });
    await example().fill('300');
    await expect(takes(2)).toContainText('200.00 × 10% = 20.00');
    await expect(remainder(3)).toHaveValue('180.00');
    await save();
    await expect(templates()).toHaveCount(2);

    await edit('Dollar plan');
    await expect(amount(1)).toHaveValue('100');
    await expect(percent(2)).toHaveValue('10');
    await expect(example()).toHaveValue('300');
    await cancel();
    await closeList();
  });

  test('removes a template after a confirmation', async () => {
    await openList();

    await dialog().getByRole('button', { name: 'Remove Dollar plan', exact: true })
      .click();
    await dialog().getByRole('button', { name: 'Keep it', exact: true })
      .click();
    await expect(row('Dollar plan')).toBeVisible();

    await dialog().getByRole('button', { name: 'Remove Dollar plan', exact: true })
      .click();
    await dialog().getByRole('button', { name: 'Yes, remove', exact: true })
      .click();
    await expect(row('Dollar plan')).toHaveCount(0);
    await expect(templates()).toHaveCount(1);
    await closeList();

    await openList();
    await expect(templates()).toHaveCount(1);
    await closeList();
  });
});
