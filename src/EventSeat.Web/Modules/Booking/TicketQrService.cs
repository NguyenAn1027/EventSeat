using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.WebUtilities;
using Net.Codecrete.QrCodeGenerator;

namespace EventSeat.Web.Modules.Booking;

public sealed class TicketQrService(IConfiguration configuration, ILogger<TicketQrService> logger)
{
    public string? Render(Guid ticketId, string traceId)
    {
        var keyId = configuration["TicketQr:KeyId"];
        var encodedKey = configuration["TicketQr:SigningKey"];
        if (keyId is not { Length: >= 1 and <= 32 }
            || !keyId.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_')
            || string.IsNullOrWhiteSpace(encodedKey))
            return Unavailable("TICKET_QR_CONFIG_INVALID", traceId);

        var key = new byte[encodedKey.Length];
        try
        {
            if (!Convert.TryFromBase64String(encodedKey, key, out var length) || length < 32)
                return Unavailable("TICKET_QR_CONFIG_INVALID", traceId);

            var body = $"eventseat:ticket:v1:{keyId}:{ticketId:D}";
            var signature = HMACSHA256.HashData(key.AsSpan(0, length), Encoding.UTF8.GetBytes(body));
            var payload = $"{body}:{WebEncoders.Base64UrlEncode(signature)}";
            var qr = QrCode.EncodeText(payload, QrCode.Ecc.Medium);
            return Convert.ToBase64String(qr.ToPngBitmap(4, 5));
        }
        catch (Exception ex) when (ex is DataTooLongException or ArgumentException or InvalidOperationException or IOException)
        {
            return Unavailable("TICKET_QR_RENDER_FAILED", traceId);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(key);
        }
    }

    private string? Unavailable(string code, string traceId)
    {
        logger.LogWarning("Ticket QR unavailable ({Code}), trace {TraceId}", code, traceId);
        return null;
    }
}
