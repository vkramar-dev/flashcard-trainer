using KramarDev.FlashcardTrainer.BIZ.Core;
using KramarDev.FlashcardTrainer.IDAL.Learning.Dto;

namespace KramarDev.FlashcardTrainer.UnitTests;

public sealed class AnswerTests
{
    [Theory]
    [InlineData(0, 0, true, 1, 0, false)]
    [InlineData(0, 0, false, 0, 1, false)]
    [InlineData(1, 0, true, 2, 0, false)]
    [InlineData(2, 0, true, 3, 0, true)]
    [InlineData(3, 0, false, 3, 1, false)]
    [InlineData(4, 0, false, 4, 1, true)]
    [InlineData(6, 0, true, 7, 0, true)]
    [InlineData(7, 0, true, 3, 0, true)]
    [InlineData(7, 4, true, 4, 1, true)]
    [InlineData(7, 5, true, 4, 1, true)]
    [InlineData(7, 6, true, 2, 1, false)]
    [InlineData(0, 7, false, 0, 2, false)]
    [InlineData(7, 7, false, 1, 2, false)]
    public void ApplyAnswer_PreservesTrainingRules(
        int know, int notKnow, bool isKnown, int expectedKnow, int expectedNotKnow, bool expectedLearnt)
    {
        CardProgressDto current = new CardProgressDto
        {
            SetId = "test-set",
            KnowCounter = know,
            NotKnowCounter = notKnow,
            IsLearnt = know > notKnow + 2
        };

        CardProgressDto result = TrainingService.ApplyAnswer(current, isKnown);

        Assert.Equal(current.SetId, result.SetId);
        Assert.Equal(expectedKnow, result.KnowCounter);
        Assert.Equal(expectedNotKnow, result.NotKnowCounter);
        Assert.Equal(expectedLearnt, result.IsLearnt);
    }
}
