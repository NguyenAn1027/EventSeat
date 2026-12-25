using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.WebUtilities;
using Net.Codecrete.QrCodeGenerator;

namespace EventSeat.Web.Modules.Booking;

public sealed class TicketQrService(IConfiguration configuration, ILogger<TicketQrService> logger)
{
    public string? BuildPayload(Guid ticketId)
    {
        var keyId = configuration["TicketQr:KeyId"];
        var encodedKey = configuration["TicketQr:SigningKey"];
        if (keyId is not { Length: >= 1 and <= 32 }
            || !keyId.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_')
            || string.IsNullOrWhiteSpace(encodedKey))
            return null;

        var key = new byte[encodedKey.Length];
        try
        {
            if (!Convert.TryFromBase64String(encodedKey, key, out var length) || length < 32)
                return null;

            var body = $"eventseat:ticket:v1:{keyId}:{ticketId:D}";
            var signature = HMACSHA256.HashData(key.AsSpan(0, length), Encoding.UTF8.GetBytes(body));
            return $"{body}:{WebEncoders.Base64UrlEncode(signature)}";
        }
        finally
        {
            CryptographicOperations.ZeroMemory(key);
        }
    }

    public bool TryVerifyPayload(string rawInput, out Guid ticketId, out string error)
    {
        ticketId = Guid.Empty;
        error = "Mã vé hoặc mã QR không hợp lệ.";
        var trimmed = rawInput?.Trim() ?? "";
        if (trimmed.Length == 0) return false;

        // Expected signed format: eventseat:ticket:v1:{keyId}:{guid}:{base64urlSig}
        var parts = trimmed.Split(':');
        if (parts.Length != 6 || parts[0] != "eventseat" || parts[1] != "ticket" || parts[2] != "v1")
        {
            error = "Định dạng mã QR không hợp lệ. Vui lòng dán đúng chuỗi QR có chữ ký của EventSeat.";
            return false;
        }
        var expectedKeyId = configuration["TicketQr:KeyId"];
        var encodedKey = configuration["TicketQr:SigningKey"];
        if (string.IsNullOrWhiteSpace(expectedKeyId) || string.IsNullOrWhiteSpace(encodedKey) || parts[3] != expectedKeyId)
        {
            error = "Khóa ký của mã QR không khớp với cấu hình hệ thống.";
            return false;
        }
        if (!Guid.TryParseExact(parts[4], "D", out ticketId))
        {
            error = "Mã định danh vé trong QR không hợp lệ.";
            return false;
        }
        var key = new byte[encodedKey.Length];
        try
        {
            if (!Convert.TryFromBase64String(encodedKey, key, out var length) || length < 32)
            {
                error = "Chưa cấu hình khóa ký QR hợp lệ.";
                return false;
            }
            var body = $"eventseat:ticket:v1:{parts[3]}:{parts[4]}";
            var expectedSig = HMACSHA256.HashData(key.AsSpan(0, length), Encoding.UTF8.GetBytes(body));
            var providedSig = WebEncoders.Base64UrlDecode(parts[5]);
            if (!CryptographicOperations.FixedTimeEquals(expectedSig, providedSig))
            {
                error = "Chữ ký mã QR không hợp lệ (có thể đã bị chỉnh sửa).";
                ticketId = Guid.Empty;
                return false;
            }
            error = "";
            return true;
        }
        catch (FormatException)
        {
            error = "Chữ ký mã QR sai định dạng.";
            ticketId = Guid.Empty;
            return false;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(key);
        }
    }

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
