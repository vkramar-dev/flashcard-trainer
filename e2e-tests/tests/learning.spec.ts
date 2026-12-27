import { test, expect } from '@playwright/test';
import { randomUUID } from 'node:crypto';
import { signIn } from './helpers/auth.ts';
import { createSet, startTest, flipCard, answerCard, openSetMenuItem, removeSet } from './helpers/sets.ts';

test('User creates and removes a flashcard set and goes through cards', async ({ page }) => {

    test.setTimeout(300_000);

    const setName = `E2E Test Set ${randomUUID()}`;
    const cardAmount = 120;
    const trainingCardAmount = 20;

    const email = 'e2e-test@example.com';
    const password = process.env.TEST_USER_PASSWORD_2;

    await signIn(page, email, password);

    await createSet(page, setName, cardAmount);

    const setTile = page.getByRole('button', {
        name: `Start training ${setName}`,
        exact: true
    });

    await expect(setTile).toBeVisible();

    await expect(setTile.getByText(`0 / ${cardAmount}`, {
        exact: true
    })).toBeVisible();

    await startTest(page, setName);

    const reviewedCards = new Set<number>();

    let savedAnswers = 0;
    page.on('response', response => {
        if (response.url().endsWith('/api/training/answer') && response.ok())
            savedAnswers++;
    });

    // Go through all cards in the training session.
    for (let i = 0; i < trainingCardAmount; i++) {

        // Verify training progress.
        const progress = Math.round(
            (i + 1) / trainingCardAmount * 100
        );

        await expect(page.getByRole('progressbar', {
            name: 'Training progress',
            exact: true
        })).toHaveAttribute('aria-valuenow', progress.toString());

        // Flip the card and verify its content.
        const cardNumber = await flipCard(page, cardAmount);

        // Verify that the card has not already been reviewed.
        expect(reviewedCards.has(cardNumber)).toBe(false);

        reviewedCards.add(cardNumber);

        // Alternate between Know and Don't know.
        const isKnown = i % 2 === 0;

        await answerCard(page, isKnown);
    }

    // Verify that all training cards have been reviewed.
    expect(reviewedCards.size).toBe(trainingCardAmount);

    // Verify training completion.
    await expect(page.getByRole('heading', {
        name: 'Training complete',
        exact: true
    })).toBeVisible();

    // Return to the sets page.
    await page.getByRole('button', {
        name: 'Back to sets',
        exact: true
    }).click();

    // The answers are saved in the background, so the last ones can still be on the way.
    await expect.poll(() => savedAnswers).toBe(trainingCardAmount);

    // Verify the statistics of the set.
    await openSetMenuItem(page, setName, 'Statistics');

    const statistics = page.locator('[id^="set-statistics-"]').filter({
        has: page.getByRole('heading', { name: setName, exact: true })
    });

    await expect(statistics.getByText('Cards in set', { exact: true }).locator('..'))
        .toHaveText(`${cardAmount}Cards in set`);
    await expect(statistics.getByText('Total cards shown', { exact: true }).locator('..'))
        .toHaveText(`${trainingCardAmount}Total cards shown`);

    // Remove the set.
    await page.goto('/#lang=en');
    await removeSet(page, setName);
});