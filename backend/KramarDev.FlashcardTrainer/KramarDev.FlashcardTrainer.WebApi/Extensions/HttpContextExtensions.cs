using System.Net;

namespace KramarDev.FlashcardTrainer.WebApi.Extensions;

internal static class HttpContextExtensions
{
    extension(HttpContext context)
    {
        public string UserName
        {
            get
            {
                return context.User?.Identity?.Name;
            }
        }

        public string IpAddress
        {
            get
            {
                return ClientIp.Normalize(
                    context.Connection.RemoteIpAddress);
            }
        }
    }
}

public static class ClientIp
{
    public static string Normalize(IPAddress address)
    {
        if (address == null)
            return null;

        if (address.IsIPv4MappedToIPv6)
            address = address.MapToIPv4();

        return address.ToString();
    }
}
