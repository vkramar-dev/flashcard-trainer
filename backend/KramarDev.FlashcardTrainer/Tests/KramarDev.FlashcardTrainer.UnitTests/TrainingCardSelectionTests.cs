using KramarDev.FlashcardTrainer.BIZ.Core;
using KramarDev.FlashcardTrainer.IBIZ.Core.Dto;
using KramarDev.FlashcardTrainer.IDAL.Learning.Dto;

namespace KramarDev.FlashcardTrainer.UnitTests;

public sealed class TrainingCardSelectionTests
{
    [Theory]
    [InlineData(0, 0, false, 0)]
    [InlineData(0, 5, false, 0)]
    [InlineData(1, 0, false, 1)]
    [InlineData(2, 0, false, 2)]
    [InlineData(3, 0, true, 6)]
    [InlineData(7, 0, true, 14)]
    [InlineData(7, 3, true, 3)]
    [InlineData(2, 3, false, 0)]
    public void GetSelectionRange_GrowsWithKnowledge(int know, int notKnow, bool isLearnt, int expected)
    {
        LearningCardDto card = new LearningCardDto
        {
            KnowCounter = know,
            NotKnowCounter = notKnow,
            IsLearnt = isLearnt
        };

        Assert.Equal(expected, TrainingService.GetSelectionRange(card));
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(3, 3)]
    [InlineData(4, 4)]
    public void SelectCards_WellKnownSet_StillReturnsUpToFourCards(int cardCount, int minimum)
    {
        LearningCardDto[] cards = CreateCards(cardCount, know: 7);

        AssertDifferentCards(cards, TrainingService.SelectCards(cards, true, 0), minimum, cardCount);
    }

    [Fact]
    public void SelectCards_LargeWellKnownSet_ReturnsAtLeastFourCards()
    {
        LearningCardDto[] cards = CreateCards(12, know: 7);

        for (int i = 0; i < 200; i++)
        {
            AssertDifferentCards(cards, TrainingService.SelectCards(cards, true, 0), 4, 12);
        }
    }

    [Theory]
    [InlineData(true, 0)]
    [InlineData(false, 7)]
    public void SelectCards_NewCardsOrHidingDisabled_ReturnsWholeSet(bool hideKnownCards, int know)
    {
        LearningCardDto[] cards = CreateCards(30, know);

        AssertDifferentCards(cards, TrainingService.SelectCards(cards, hideKnownCards, 0), 30, 30);
    }

    [Theory]
    [InlineData(4, 4)]
    [InlineData(20, 20)]
    [InlineData(100, 30)]
    public void SelectCards_RespectsMaxCards(int maxCards, int expected)
    {
        LearningCardDto[] cards = CreateCards(30, know: 0);

        AssertDifferentCards(cards, TrainingService.SelectCards(cards, true, maxCards), expected, expected);
    }

    private static LearningCardDto[] CreateCards(int count, int know)
    {
        return Enumerable.Range(0, count).Select(i => new LearningCardDto
        {
            Id = $"id {i}",
            FrontSide = $"front {i}",
            BackSide = $"back {i}",
            KnowCounter = know,
            IsLearnt = know > 2
        }).ToArray();
    }

    private static void AssertDifferentCards(LearningCardDto[] all, CardDto[] selected, int minimum, int maximum)
    {
        Assert.InRange(selected.Length, minimum, maximum);
        Assert.Equal(selected.Length, selected.Select(card => card.Id).Distinct().Count());
        Assert.All(selected, card => Assert.Contains(all, source =>
            source.Id == card.Id && source.FrontSide == card.Front && source.BackSide == card.Back));
    }
}
