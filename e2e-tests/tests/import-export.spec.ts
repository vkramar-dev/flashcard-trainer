import { test, expect, Locator, Page } from '@playwright/test';
import { randomUUID } from 'node:crypto';
import { readFile } from 'node:fs/promises';
import { signIn } from './helpers/auth.ts';
import { createSet, openSetForEditing, openSetMenuItem, removeSet } from './helpers/sets.ts';

test('User imports cards, exports the set and imports the exported file', async ({ page }) => {
    const setName = `E2E Test Set ${randomUUID()}`;

    const setTile = page.getByRole('button', {
        name: `Start training ${setName}`,
        exact: true
    });

    await signIn(page, 'e2e-test@example.com', process.env.TEST_USER_PASSWORD_2);
    await createSet(page, setName, 1);
    await expect(setTile.getByText('0 / 1', { exact: true })).toBeVisible();

    // A comma, quotes and a line break inside a value are the difficult parts of the format.
    const csv = [
        '"Haus, Hof","the ""house"" and yard"',
        'Зелёное яблоко,"green\napple"'
    ].join('\r\n');

    await importCsv(page, setName, 'Append to the existing cards', Buffer.from(csv));
    await expect(setTile.getByText('0 / 3', { exact: true })).toBeVisible();

    const exported = await exportCsv(page, setName);

    // The mark at the start tells Excel that the file is in UTF-8.
    expect(exported.toString('utf8')).toBe(`\uFEFFFront 1,Back 1\r\n${csv}`);

    // These cards are already in the set. The server sends a code, the page translates it.
    const rejected = await submitImport(page, setName, 'Append to the existing cards', exported);
    await expect(rejected.getByRole('alert')).toHaveText(
        'A card with the front "Front 1" already exists in this set.');
    await rejected.getByRole('button', { name: 'Cancel', exact: true }).click();
    await expect(rejected).not.toBeVisible();

    await importCsv(page, setName, 'Replace all existing cards', exported);
    await expect(setTile.getByText('0 / 3', { exact: true })).toBeVisible();

    await openSetForEditing(page, setName);

    const frontInputs = page.getByLabel('Front', { exact: true });
    const backInputs = page.getByLabel('Back', { exact: true });

    await expect(frontInputs).toHaveCount(3);
    await expect(frontInputs.nth(0)).toHaveValue('Front 1');
    await expect(backInputs.nth(0)).toHaveValue('Back 1');
    await expect(frontInputs.nth(1)).toHaveValue('Haus, Hof');
    await expect(backInputs.nth(1)).toHaveValue('the "house" and yard');
    await expect(frontInputs.nth(2)).toHaveValue('Зелёное яблоко');
    await expect(backInputs.nth(2)).toHaveValue('green\napple');

    await page.goto('/#lang=en');
    await removeSet(page, setName);
});

async function importCsv(
    page: Page,
    setName: string,
    mode: string,
    file: Buffer
): Promise<void> {
    const dialog = await submitImport(page, setName, mode, file);

    // The dialog stays open when the import fails.
    await expect(dialog).not.toBeVisible();
}

async function submitImport(
    page: Page,
    setName: string,
    mode: string,
    file: Buffer
): Promise<Locator> {
    await openSetMenuItem(page, setName, 'Import');

    const dialog = page.getByRole('dialog', { name: `Import cards into ${setName}` });

    await dialog.locator('input[type="file"]').setInputFiles({
        name: 'cards.csv',
        mimeType: 'text/csv',
        buffer: file
    });
    await expect(dialog.getByText('ready to import')).toBeVisible();

    await dialog.getByRole('radio', { name: mode, exact: true }).check();
    await dialog.getByRole('button', { name: 'Import', exact: true }).click();

    return dialog;
}

async function exportCsv(page: Page, setName: string): Promise<Buffer> {
    const downloadPromise = page.waitForEvent('download');
    await openSetMenuItem(page, setName, 'Export');

    const download = await downloadPromise;
    expect(download.suggestedFilename()).toBe(`${setName.replaceAll(' ', '-')}.csv`);

    return readFile(await download.path());
}
