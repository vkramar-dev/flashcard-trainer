using System.ComponentModel.DataAnnotations;
using KramarDev.FlashcardTrainer.IDAL.Learning;
using KramarDev.FlashcardTrainer.IDAL.Learning.Dto;

namespace KramarDev.FlashcardTrainer.BIZ.Core;

// A missing record is normal: the user simply has not changed anything yet.
// Reads return the defaults, and the first change creates the record.
public sealed class SettingsService : ISettingsService
{
    internal const int MinCardsPerTrainingSession = 4;

    internal static readonly UserSettingsDto Defaults = new UserSettingsDto
    {
        ColorScheme = "graphite",
        HideKnownCards = true,
        MaxCardsPerTrainingSession = 20
    };

    private static readonly HashSet<string> _supportedColorSchemes = new HashSet<string>(StringComparer.Ordinal)
    {
        "coastal",
        "porcelain",
        "mist",
        "slate",
        "espresso",
        "graphite",
        "indigo",
        "midnight",
        "forest"
    };

    private readonly ILearningUnitOfWork _unitOfWork;

    public SettingsService(ILearningUnitOfWork unitOfWork)
    {
        _unitOfWork = unitOfWork;
    }

    public async Task<SettingsDto> GetSettingsAsync(string userName, CT cancellationToken)
    {
        UserSettingsDto settings =
            await _unitOfWork.Settings.GetAsync(userName, cancellationToken) ?? Defaults;

        return new SettingsDto
        {
            ColorScheme = settings.ColorScheme,
            HideKnownCards = settings.HideKnownCards,
            MaxCardsPerTrainingSession = settings.MaxCardsPerTrainingSession
        };
    }

    public Task SetColorSchemeAsync(string userName, string schemeName, CT cancellationToken)
    {
        if (schemeName == null || !_supportedColorSchemes.Contains(schemeName))
        {
            throw new ValidationException("Color scheme is not supported.");
        }

        return SaveAsync(
            userName,
            () => _unitOfWork.Settings.SetColorSchemeAsync(userName, schemeName, cancellationToken),
            cancellationToken);
    }

    public Task SetMaxCardsPerTrainingSessionAsync(
        string userName,
        int maxCardsPerTrainingSession,
        CT cancellationToken)
    {
        // Zero means no limit.
        if (maxCardsPerTrainingSession != 0 && maxCardsPerTrainingSession < MinCardsPerTrainingSession)
        {
            throw new ValidationException("Max cards per training session must be 0 or at least 4.");
        }

        return SaveAsync(
            userName,
            () => _unitOfWork.Settings.SetMaxCardsPerTrainingSessionAsync(
                userName, maxCardsPerTrainingSession, cancellationToken),
            cancellationToken);
    }

    public Task SetHideKnownCardsAsync(string userName, bool hideKnownCards, CT cancellationToken)
    {
        return SaveAsync(
            userName,
            () => _unitOfWork.Settings.SetHideKnownCardsAsync(userName, hideKnownCards, cancellationToken),
            cancellationToken);
    }

    private async Task SaveAsync(string userName, Func<Task<bool>> save, CT cancellationToken)
    {
        if (await save())
        {
            return;
        }

        // Another request may create the record first. Either way it exists afterwards.
        await _unitOfWork.Settings.CreateIfMissingAsync(userName, Defaults, cancellationToken);

        if (!await save())
        {
            throw new InvalidOperationException("The settings were not saved.");
        }
    }
}
