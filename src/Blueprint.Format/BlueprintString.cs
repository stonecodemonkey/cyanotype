using System.IO.Compression;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Blueprint.Format;

/// <summary>
/// A blueprint string is a version byte ('0'), then Base64 of zlib-compressed JSON.
/// </summary>
public static class BlueprintString
{
    public const char VersionByte = '0';

    private static readonly JsonSerializerOptions WriteOptions = new()
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    /// <summary>Decodes a blueprint string, or parses plain JSON when the text starts with '{'.</summary>
    public static JsonNode Decode(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        string trimmed = text.Trim();
        if (trimmed.Length == 0)
            throw new FormatException("The blueprint string is empty.");

        string json = trimmed[0] == '{' ? trimmed : DecodeToJson(trimmed);
        return JsonNode.Parse(json, documentOptions: new JsonDocumentOptions { MaxDepth = 512 })
            ?? throw new FormatException("The blueprint string holds no JSON.");
    }

    /// <summary>Encodes JSON as a blueprint string the game accepts.</summary>
    public static string Encode(JsonNode root)
    {
        ArgumentNullException.ThrowIfNull(root);
        // Relaxed escaping keeps labels readable (the game writes UTF-8, not \u escapes).
        byte[] json = Encoding.UTF8.GetBytes(root.ToJsonString(WriteOptions));
        using var buffer = new MemoryStream();
        using (var zlib = new ZLibStream(buffer, CompressionLevel.SmallestSize, leaveOpen: true))
            zlib.Write(json);
        return VersionByte + Convert.ToBase64String(buffer.GetBuffer(), 0, (int)buffer.Length);
    }

    private static string DecodeToJson(string text)
    {
        if (text[0] != VersionByte)
            throw new FormatException($"Unknown blueprint string version '{text[0]}' (expected '{VersionByte}').");

        byte[] compressed;
        try
        {
            compressed = Convert.FromBase64String(text[1..]);
        }
        catch (FormatException e)
        {
            throw new FormatException("The blueprint string is not valid Base64.", e);
        }

        try
        {
            using var zlib = new ZLibStream(new MemoryStream(compressed), CompressionMode.Decompress);
            using var reader = new StreamReader(zlib, Encoding.UTF8);
            return reader.ReadToEnd();
        }
        catch (InvalidDataException e)
        {
            throw new FormatException("The blueprint string's data is not valid zlib.", e);
        }
    }
}
