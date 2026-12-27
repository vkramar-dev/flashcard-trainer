using KramarDev.FlashcardTrainer.DAL.Learning.Database;
using KramarDev.FlashcardTrainer.DAL.Learning.Database.Documents;
using KramarDev.FlashcardTrainer.IDAL.Learning;
using KramarDev.FlashcardTrainer.IDAL.Learning.Dto;
using MongoDB.Driver;

namespace KramarDev.FlashcardTrainer.DAL.Learning;

internal sealed class SettingsRepository : ISettingsRepository
{
    private readonly LearningSession _session;
    private readonly IMongoCollection<SettingsDocument> _settings;

    internal SettingsRepository(LearningSession session)
    {
        _session = session;
        _settings = session.Database.Settings;
    }

    public Task<UserSettingsDto> GetAsync(string userName, CT cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(userName);

        return _session.ExecuteAsync((session, token) =>
            _settings.Find(session, item => item.UserName == userName)
                .Project(item => new UserSettingsDto
                {
                    ColorScheme = item.Settings.ColorScheme,
                    HideKnownCards = item.Settings.HideKnownCards,
                    MaxCardsPerTrainingSession = item.Settings.MaxCardsPerTrainingSession
                })
                .FirstOrDefaultAsync(token), cancellationToken);
    }

    public async Task<bool> CreateIfMissingAsync(
        string userName,
        UserSettingsDto settings,
        CT cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(userName);
        ArgumentNullException.ThrowIfNull(settings);

        LearningSettings initial = new LearningSettings
        {
            ColorScheme = settings.ColorScheme,
            HideKnownCards = settings.HideKnownCards,
            MaxCardsPerTrainingSession = settings.MaxCardsPerTrainingSession
        };

        UpdateResult result = await _session.ExecuteAsync((session, token) =>
            _settings.UpdateOneAsync(session,
                item => item.UserName == userName,
                Builders<SettingsDocument>.Update.SetOnInsert(item => item.Settings, initial),
                new UpdateOptions { IsUpsert = true }, token), cancellationToken);

        return result.UpsertedId != null;
    }

    public Task<bool> SetColorSchemeAsync(string userName, string colorScheme, CT cancellationToken)
    {
        return UpdateAsync(userName,
            Builders<SettingsDocument>.Update.Set(item => item.Settings.ColorScheme, colorScheme),
            cancellationToken);
    }

    public Task<bool> SetHideKnownCardsAsync(string userName, bool hideKnownCards, CT cancellationToken)
    {
        return UpdateAsync(userName,
            Builders<SettingsDocument>.Update.Set(item => item.Settings.HideKnownCards, hideKnownCards),
            cancellationToken);
    }

    public Task<bool> SetMaxCardsPerTrainingSessionAsync(
        string userName,
        int maxCardsPerTrainingSession,
        CT cancellationToken)
    {
        return UpdateAsync(userName,
            Builders<SettingsDocument>.Update.Set(
                item => item.Settings.MaxCardsPerTrainingSession, maxCardsPerTrainingSession),
            cancellationToken);
    }

    private async Task<bool> UpdateAsync(
        string userName,
        UpdateDefinition<SettingsDocument> update,
        CT cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(userName);

        UpdateResult result = await _session.ExecuteAsync((session, token) =>
            _settings.UpdateOneAsync(session, item => item.UserName == userName, update, cancellationToken: token),
            cancellationToken);

        return result.MatchedCount != 0;
    }
}
