import { Page, expect } from '@playwright/test';

export async function signIn(
    page: Page,
    email: string,
    password: string | undefined
): Promise<void> {
    if (!password)
        throw new Error(`Password is not configured for ${email}`);

    await page.goto('/#lang=en');

    const header = page.getByRole('banner');

    // Sign in.
    await header.getByRole('button', {
        name: 'Sign In',
        exact: true
    }).click();

    const authDialog = page.getByRole('dialog');

    await authDialog.getByLabel('Email').fill(email);
    await authDialog.getByLabel('Password').fill(password);

    const stateResponsePromise = page.waitForResponse(response =>
        response.url().endsWith('/api/app/state') &&
        response.ok()
    );

    await authDialog.getByRole('button', {
        name: 'Sign In',
        exact: true
    }).click();

    await expect(authDialog).not.toBeVisible();
    await stateResponsePromise;

    await expect(header.getByText(email, {
        exact: true
    })).toBeVisible();
}