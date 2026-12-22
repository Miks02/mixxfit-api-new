using System.Buffers.Text;
using System.Text.Json;

namespace MixxFit.Api.Common.Pagination;

public record Cursor(DateTime CreatedAt, Guid Id)
{
    public string Encode() => Base64Url.EncodeToString(JsonSerializer.SerializeToUtf8Bytes(this));

    public static int ClampLimit(int limit) => Math.Clamp(limit, 1, 100);
    
    public static Cursor? Decode(string value)
    {
        try
        {
            return JsonSerializer.Deserialize<Cursor>(Base64Url.DecodeFromChars(value));
        }
        catch (Exception ex) when (ex is FormatException or JsonException)
        {
            return null;
        }
    }
};

public sealed record CursorPage<T>(IReadOnlyList<T> Items, string? NextCursor);
