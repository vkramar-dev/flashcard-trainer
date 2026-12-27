import { test, expect } from '@playwright/test';
import { randomUUID } from 'node:crypto';
import { signIn } from './helpers/auth.ts';
import { createSet, removeSet } from './helpers/sets.ts';

test('Late responses from a previous session do not affect the next user', async ({ page }) => {
    const firstEmail = 'integration-test@example.com';
    const secondEmail = 'e2e-test@example.com';
    const firstPassword = process.env.TEST_USER_PASSWORD_1;
    const secondPassword = process.env.TEST_USER_PASSWORD_2;

    if (!firstPassword)
        throw new Error('TEST_USER_PASSWORD_1 is not configured');

    if (!secondPassword)
        throw new Error('TEST_USER_PASSWORD_2 is not configured');

    const setName = `Session Race ${randomUUID()}`;
    const header = page.getByRole('banner');

    await signIn(page, firstEmail, firstPassword);
    await createSet(page, setName, 1);

    const firstUserSet = page.getByRole('button', {
        name: `Start training ${setName}`,
        exact: true
    });

    await expect(firstUserSet).toBeVisible();

    await header.getByRole('button', {
        name: 'Sign Out',
        exact: true
    }).click();

    await expect(
        page.getByRole('heading', { name: 'Learn with Flashcards' })
    ).toBeVisible();

    let releaseHeldState: (() => void) | undefined;
    const heldState = new Promise<void>((resolve) => {
        releaseHeldState = resolve;
    });
    let holdNextAppState = true;

    await page.route('**/api/app/state', async (route) => {
        if (holdNextAppState) {
            holdNextAppState = false;
            await heldState;
        }

        await route.continue();
    });

    await header.getByRole('button', {
        name: 'Sign In',
        exact: true
    }).click();

    const dialog = page.getByRole('dialog');
    await dialog.getByLabel('Email').fill(firstEmail);
    await dialog.getByLabel('Password', { exact: false }).fill(firstPassword);

    const heldStateRequest = page.waitForRequest((request) =>
        request.url().includes('/api/app/state') &&
        request.method() === 'GET'
    );

    await dialog.getByRole('button', {
        name: 'Sign In',
        exact: true
    }).click();

    await expect(dialog).not.toBeVisible();
    await expect(header.getByText(firstEmail, { exact: true })).toBeVisible();
    await heldStateRequest;

    await header.getByRole('button', {
        name: 'Sign Out',
        exact: true
    }).click();

    await expect(
        page.getByRole('heading', { name: 'Learn with Flashcards' })
    ).toBeVisible();

    await expect(firstUserSet).toHaveCount(0);

    // Keep the same document so the held request from the previous session stays in flight.
    await header.getByRole('button', {
        name: 'Sign In',
        exact: true
    }).click();

    await dialog.getByLabel('Email').fill(secondEmail);
    await dialog.getByLabel('Password', { exact: false }).fill(secondPassword);

    const secondUserStateResponse = page.waitForResponse((response) =>
        response.url().includes('/api/app/state') &&
        response.request().method() === 'GET' &&
        response.ok()
    );

    await dialog.getByRole('button', {
        name: 'Sign In',
        exact: true
    }).click();

    await expect(dialog).not.toBeVisible();
    await secondUserStateResponse;

    await expect(header.getByText(secondEmail, { exact: true })).toBeVisible();
    await expect(firstUserSet).toHaveCount(0);

    const releasedStateResponse = page.waitForResponse((response) =>
        response.url().includes('/api/app/state') &&
        response.request().method() === 'GET'
    );

    releaseHeldState?.();
    await releasedStateResponse;

    await expect(header.getByText(secondEmail, { exact: true })).toBeVisible();
    await expect(firstUserSet).toHaveCount(0);
    await expect(page.getByText('Could not load your sets.')).toHaveCount(0);
    await expect(page.getByText('Something went wrong')).toHaveCount(0);

    await header.getByRole('button', {
        name: 'Sign Out',
        exact: true
    }).click();

    await signIn(page, firstEmail, firstPassword);
    await removeSet(page, setName);
});
