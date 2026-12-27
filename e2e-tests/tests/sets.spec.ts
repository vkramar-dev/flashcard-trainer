import { test, expect } from '@playwright/test';
import { randomUUID } from 'node:crypto';
import { signIn } from './helpers/auth.ts';
import { createSet, openSetForEditing, removeSet } from './helpers/sets.ts';

test('User creates and removes a flashcard set', async ({ page }) => {
    const setName = `E2E Test Set ${randomUUID()}`;

    const email = 'e2e-test@example.com';
    const password = process.env.TEST_USER_PASSWORD_2;

    await signIn(page, email, password);
    await createSet(page, setName, 2);

    const setTile = page.getByRole('button', {
        name: `Start training ${setName}`,
        exact: true
    });

    await expect(setTile).toBeVisible();
    await expect(setTile.getByText('0 / 2')).toBeVisible();

    // Verify persistence.
    await page.reload();

    await expect(setTile).toBeVisible();
    await expect(setTile.getByText('0 / 2')).toBeVisible();

    await removeSet(page, setName);
});

test('User edits an existing flashcard set', async ({ page }) => {
    const setName = `E2E Test Set ${randomUUID()}`;
    const updatedSetName = `${setName} Edited`;

    const email = 'e2e-test@example.com';
    const password = process.env.TEST_USER_PASSWORD_2;

    await signIn(page, email, password);
    await createSet(page, setName, 2);

    const originalSetTile = page.getByRole('button', {
        name: `Start training ${setName}`,
        exact: true
    });

    await expect(originalSetTile).toBeVisible();
    await expect(originalSetTile.getByText('0 / 2')).toBeVisible();

    // Open the existing set for editing.
    await openSetForEditing(page, setName);

    const frontInputs = page.getByLabel('Front', { exact: true });
    const backInputs = page.getByLabel('Back', { exact: true });

    await expect(frontInputs).toHaveCount(2);
    await expect(backInputs).toHaveCount(2);

    await expect(page.getByLabel('Set name')).toHaveValue(setName);

    await expect(frontInputs.nth(0)).toHaveValue('Front 1');
    await expect(backInputs.nth(0)).toHaveValue('Back 1');
    await expect(frontInputs.nth(1)).toHaveValue('Front 2');
    await expect(backInputs.nth(1)).toHaveValue('Back 2');

    // Rename the set and edit the first card.
    await page.getByLabel('Set name').fill(updatedSetName);
    await frontInputs.nth(0).fill('Green apple');
    await backInputs.nth(0).fill('Зелёное яблоко');

    // Remove the second card.
    await page.getByRole('button', {
        name: 'Remove card 2',
        exact: true
    }).click();

    await expect(frontInputs).toHaveCount(1);
    await expect(backInputs).toHaveCount(1);
    await expect(frontInputs.nth(0)).toHaveValue('Green apple');
    await expect(backInputs.nth(0)).toHaveValue('Зелёное яблоко');

    // Add two new cards.
    const addCardButton = page.getByRole('button', {
        name: 'Add card',
        exact: true
    }).first();

    await addCardButton.click();

    await frontInputs.nth(1).fill('Banana');
    await backInputs.nth(1).fill('Банан');

    await addCardButton.click();

    await frontInputs.nth(2).fill('Pear');
    await backInputs.nth(2).fill('Груша');

    await expect(frontInputs).toHaveCount(3);
    await expect(backInputs).toHaveCount(3);

    // Save the updated set.
    await page.getByRole('button', {
        name: 'Save',
        exact: true
    }).first().click();

    const updatedSetTile = page.getByRole('button', {
        name: `Start training ${updatedSetName}`,
        exact: true
    });

    await expect(updatedSetTile).toBeVisible();
    await expect(updatedSetTile.getByText('0 / 3')).toBeVisible();
    await expect(originalSetTile).not.toBeVisible();

    // Verify persistence after reloading the application.
    await page.reload();

    await expect(updatedSetTile).toBeVisible();
    await expect(updatedSetTile.getByText('0 / 3')).toBeVisible();
    await expect(originalSetTile).not.toBeVisible();

    // Reopen the set and verify the persisted card contents.
    await openSetForEditing(page, updatedSetName);

    await expect(page.getByLabel('Set name')).toHaveValue(updatedSetName);
    await expect(frontInputs).toHaveCount(3);
    await expect(backInputs).toHaveCount(3);

    await expect(frontInputs.nth(0)).toHaveValue('Green apple');
    await expect(backInputs.nth(0)).toHaveValue('Зелёное яблоко');

    await expect(frontInputs.nth(1)).toHaveValue('Banana');
    await expect(backInputs.nth(1)).toHaveValue('Банан');

    await expect(frontInputs.nth(2)).toHaveValue('Pear');
    await expect(backInputs.nth(2)).toHaveValue('Груша');

    // Return to the set list without making further changes.
    await page.goto('/#lang=en');

    await expect(updatedSetTile).toBeVisible();

    // Remove the test data.
    await removeSet(page, updatedSetName);
});