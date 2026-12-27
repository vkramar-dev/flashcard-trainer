import { test, expect } from '@playwright/test';
import { randomUUID } from 'node:crypto';
import { signIn } from './helpers/auth.ts';
import { createSet, startTest, flipCard, answerCard, removeSet } from './helpers/sets.ts';

test('The next card does not wait for the server', async ({ page }) => {
    const setName = `Instant Answer ${randomUUID()}`;
    const cardAmount = 3;

    await signIn(page, 'e2e-test@example.com', process.env.TEST_USER_PASSWORD_2);
    await createSet(page, setName, cardAmount);
    await startTest(page, setName);

    let releaseAnswers: (() => void) | undefined;
    const held = new Promise<void>((resolve) => {
        releaseAnswers = resolve;
    });
    const statuses: number[] = [];

    await page.route('**/api/training/answer', async (route) => {
        await held;
        const response = await route.fetch();
        statuses.push(response.status());
        await route.fulfill({ response });
    });

    for (let i = 0; i < cardAmount; i++) {
        await expect(page.getByText(`Card ${i + 1} of ${cardAmount}`, { exact: true })).toBeVisible();
        await flipCard(page, cardAmount);
        await answerCard(page, true);
    }

    await expect(page.getByRole('heading', { name: 'Training complete', exact: true })).toBeVisible();
    expect(statuses).toHaveLength(0);

    // The answers were only delayed, not lost.
    releaseAnswers?.();
    await expect.poll(() => statuses).toEqual([204, 204, 204]);

    await page.getByRole('button', { name: 'Back to sets', exact: true }).click();
    await removeSet(page, setName);
});
