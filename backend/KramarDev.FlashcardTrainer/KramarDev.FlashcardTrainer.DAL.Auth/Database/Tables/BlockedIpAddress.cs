namespace KramarDev.FlashcardTrainer.DAL.Auth.Database.Tables;

internal sealed class BlockedIpAddress
{
    public DateTime ExpAt { get; set; }

    public string IpAddress { get; set; }
}
