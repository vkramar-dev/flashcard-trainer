import { test, expect } from '@playwright/test';

test('User sign in, session restoration and sign out', async ({ page }) => {
    const email = 'integration-test@example.com';
    const password = process.env.TEST_USER_PASSWORD_1;

    if (!password)
        throw new Error('TEST_USER_PASSWORD_1 is not configured');

    await page.goto('/#lang=en');

    const header = page.getByRole('banner');

    // Verify that the user is not authenticated.
    await expect(
        page.getByRole('heading', { name: 'Learn with Flashcards' })
    ).toBeVisible();

    // Open the sign-in dialog.
    await header.getByRole('button', {
        name: 'Sign In',
        exact: true
    }).click();

    const dialog = page.getByRole('dialog');

    await expect(dialog).toBeVisible();

    // Enter credentials.
    await dialog.getByLabel('Email').fill(email);
    await dialog.getByLabel('Password', { exact: false }).fill(password);

    // Sign in.
    await dialog.getByRole('button', {
        name: 'Sign In',
        exact: true
    }).click();

    await expect(dialog).not.toBeVisible();

    await expect(header.getByText(email, {
        exact: true
    })).toBeVisible();

    const signOutButton = header.getByRole('button', {
        name: 'Sign Out',
        exact: true
    });

    await expect(signOutButton).toBeVisible();

    // Verify session restoration.
    await page.reload();

    await expect(header.getByText(email, {
        exact: true
    })).toBeVisible();

    await expect(signOutButton).toBeVisible();

    // Sign out.
    await signOutButton.click();

    await expect(signOutButton).not.toBeVisible();

    await expect(
        page.getByRole('heading', { name: 'Learn with Flashcards' })
    ).toBeVisible();

    // Verify that the session is no longer restored.
    await page.reload();

    await expect(
        page.getByRole('heading', { name: 'Learn with Flashcards' })
    ).toBeVisible();

    await expect(signOutButton).not.toBeVisible();
});

test('User cannot sign in with an incorrect password', async ({ page }) => {
    await page.goto('/#lang=en');

    const header = page.getByRole('banner');

    await header.getByRole('button', {
        name: 'Sign In',
        exact: true
    }).click();

    const dialog = page.getByRole('dialog');

    await dialog.getByLabel('Email').fill('integration-test@example.com');
    await dialog.getByLabel('Password').fill('IncorrectPassword!123');

    const responsePromise = page.waitForResponse(response =>
        response.url().endsWith('/api/auth/login') &&
        response.request().method() === 'POST'
    );

    await dialog.getByRole('button', {
        name: 'Sign In',
        exact: true
    }).click();

    const response = await responsePromise;

    expect(response.status()).toBe(401);

    await expect(dialog.getByRole('alert')).toBeVisible();

    await expect(dialog).toBeVisible();

    await dialog.getByRole('button', {
        name: 'Cancel',
        exact: true
    }).click();

    await expect(dialog).not.toBeVisible();

    await expect(header.getByRole('button', {
        name: 'Sign In',
        exact: true
    })).toBeVisible();

    await page.reload();

    await expect(page.getByRole('heading', {
        name: 'Learn with Flashcards'
    })).toBeVisible();
});