import { Page, expect } from '@playwright/test';

export async function startTest(page: Page, setName: string): Promise<void> {

    await page.getByRole('button', {
        name: `Start training ${setName}`,
        exact: true
    }).click();

    await expect(page.getByRole('heading', {
        name: setName,
        exact: true
    })).toBeVisible();
}

export async function createSet(
    page: Page,
    setName: string,
    cardCount: number
): Promise<void> {

    if (!Number.isInteger(cardCount) || cardCount < 1) {
        throw new Error('cardCount must be a positive integer.');
    }

    await page.getByRole('button', {
        name: 'Create first set',
        exact: true
    }).or(page.getByRole('button', {
        name: 'New set',
        exact: true
    })).click();

    await expect(page.getByRole('heading', {
        name: 'New set',
        exact: true
    })).toBeVisible();

    // Enter the set name.
    await page.getByLabel('Set name').fill(setName);

    // Generate and fill cards.
    for (let i = 0; i < cardCount; i++) {

        if (i > 0) {
            await page.getByRole('button', {
                name: 'Add card',
                exact: true
            }).first().click();
        }

        await page.getByLabel('Front', { exact: true })
            .nth(i).fill(`Front ${i + 1}`);

        await page.getByLabel('Back', { exact: true })
            .nth(i).fill(`Back ${i + 1}`);
    }

    // Save the set.
    await page.getByRole('button', {
        name: 'Save',
        exact: true
    }).first().click();
}

export async function openSetMenuItem(page: Page, setName: string, item: string): Promise<void> {
    await page.getByRole('button', {
        name: `Actions for ${setName}`,
        exact: true
    }).click();

    await page.getByRole('menuitem', { name: item, exact: true }).click();
}

export async function openSetForEditing(
    page: Page,
    setName: string
): Promise<void> {
    await page.getByRole('button', {
        name: `Actions for ${setName}`,
        exact: true
    }).click();

    await page.getByRole('menuitem', {
        name: 'Add/Edit',
        exact: true
    }).click();

    await expect(page.getByLabel('Set name')).toBeVisible();
}

export async function removeSet(page: Page, setName: string): Promise<void> {
        const setTile = page.getByRole('button', {
        name: `Start training ${setName}`,
        exact: true
    });

    // Open the set actions menu.
    await page.getByRole('button', {
        name: `Actions for ${setName}`,
        exact: true
    }).click();

    await page.getByRole('menuitem', {
        name: 'Remove',
        exact: true
    }).click();

    // Confirm removal.
    const removeDialog = page.getByRole('dialog');

    await expect(removeDialog).toBeVisible();
    await expect(removeDialog).toContainText(setName);

    await removeDialog.getByRole('button', {
        name: 'Remove',
        exact: true
    }).click();

    await expect(removeDialog).not.toBeVisible();
    await expect(setTile).not.toBeVisible();

    // Verify that the set was permanently removed.
    const stateResponsePromise = page.waitForResponse(response =>
        response.url().endsWith('/api/app/state') &&
        response.ok()
    );

    await page.reload();
    await stateResponsePromise;

    await expect(page.getByRole('button', {
        name: 'Create first set',
        exact: true
    }).or(page.getByRole('button', {
        name: 'New set',
        exact: true
    }))).toBeVisible();

    await expect(setTile).not.toBeVisible();
}

export async function flipCard(page: Page, cardAmount: number): Promise<number> {

    const visibleFace = page.locator('[aria-hidden="false"]');

    const front = visibleFace.getByText(/^Front \d+$/);

    await expect(front).toBeVisible();

    const frontText = await front.innerText();
    const cardNumber = Number(frontText.substring('Front '.length));

    expect(cardNumber).toBeGreaterThanOrEqual(1);
    expect(cardNumber).toBeLessThanOrEqual(cardAmount);

    // Flip the card.
    await front.click();

    // Verify the corresponding back side.
    await expect(visibleFace.getByText(`Back ${cardNumber}`, {
        exact: true
    })).toBeVisible();

    return cardNumber;
}

export async function answerCard(page: Page, isKnown: boolean): Promise<void> {

    const answerButton = page.getByRole('button', {
        name: isKnown
            ? /^Next\s+I know this$/i
            : /^Next\s+I don't know this$/i
    });

    await expect(answerButton).toBeVisible();
    await expect(answerButton).toBeEnabled();

    await answerButton.click();

    // The application takes an answer within 350 ms after the previous one for a double click
    // and ignores it. Without the pause the test is sometimes faster than that.
    await page.waitForTimeout(400);
}