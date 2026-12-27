using KramarDev.FlashcardTrainer.BIZ.Core;
using KramarDev.FlashcardTrainer.IBIZ.Core.Dto;
using KramarDev.FlashcardTrainer.IDAL.Learning.Dto;

namespace KramarDev.FlashcardTrainer.UnitTests;

public sealed class StatisticsServiceTests : IDisposable
{
    private const string UserName = "learner@example.test";

    private readonly FakeStatisticsUnitOfWork _unitOfWork = new();
    private readonly StatisticsService _service;

    public StatisticsServiceTests()
    {
        _service = new StatisticsService(_unitOfWork);
    }

    [Fact]
    public async Task GetStatistics_WithoutSets_ReturnsEmptyArray()
    {
        Assert.Empty(await _service.GetStatisticsAsync(UserName, CancellationToken.None));
    }

    [Fact]
    public async Task GetStatistics_SetWithoutCards_ReturnsZerosAndEmptyArray()
    {
        _unitOfWork.AllSets = [new SetDto { Id = "empty", SetName = "Empty" }];

        SetStatisticsDto set = Assert.Single(
            await _service.GetStatisticsAsync(UserName, CancellationToken.None));

        Assert.Equal("empty", set.SetId);
        Assert.Equal("Empty", set.SetName);
        Assert.Equal(0, set.TotalCards);
        Assert.Equal(0, set.LearntCards);
        Assert.Equal(0, set.TotalCardsShown);
        // The frontend reads the length without a null check.
        Assert.NotNull(set.HardestCards);
        Assert.Empty(set.HardestCards);
    }

    [Fact]
    public async Task GetStatistics_MatchesResultsBySetAndKeepsSetOrder()
    {
        _unitOfWork.AllSets =
        [
            new SetDto { Id = "a", SetName = "Animals" },
            new SetDto { Id = "b", SetName = "Birds" }
        ];
        _unitOfWork.Counts =
        [
            new SetCardCountsDto { SetId = "b", TotalCards = 5, LearntCards = 2, TotalShown = 40 },
            new SetCardCountsDto { SetId = "a", TotalCards = 9, LearntCards = 1, TotalShown = 70 }
        ];
        _unitOfWork.Hardest =
        [
            new SetHardestCardsDto
            {
                SetId = "b",
                Cards =
                [
                    new HardCardDto
                    {
                        Id = "card", FrontSide = "owl", BackSide = "сова", TotalKnow = 5, TotalNotKnow = 12
                    }
                ]
            }
        ];

        SetStatisticsDto[] sets = await _service.GetStatisticsAsync(UserName, CancellationToken.None);

        Assert.Equal(["a", "b"], sets.Select(set => set.SetId));
        Assert.Equal([9, 5], sets.Select(set => set.TotalCards));
        Assert.Equal([1, 2], sets.Select(set => set.LearntCards));
        Assert.Equal([70, 40], sets.Select(set => set.TotalCardsShown));
        Assert.Empty(sets[0].HardestCards);

        FullCardDto card = Assert.Single(sets[1].HardestCards);
        Assert.Equal("card", card.Id);
        Assert.Equal("owl", card.Front);
        Assert.Equal("сова", card.Back);
        Assert.Equal(12, card.UnknownCount);
        Assert.Equal(17, card.ShownCount);
    }

    public void Dispose()
    {
        _unitOfWork.Dispose();
    }
}
