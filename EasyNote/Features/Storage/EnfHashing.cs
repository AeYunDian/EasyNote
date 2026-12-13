using System.IO;
using System.Security.Cryptography;

namespace EasyNote.Features.Storage;

public static class EnfHashing
{
    public const int ShortLength = 16;
    public const string NoteExtension = ".xml";

    /// <summary>SHA256 前 16 位，小写十六进制。</summary>
    public static string ShortHash(byte[] content)
        => Convert.ToHexString(SHA256.HashData(content))
                  .ToLowerInvariant()[..ShortLength];

    /// <summary>只接受 notes/[0-9a-f]{16}.xml，防路径穿越。</summary>
    public static bool IsValidNotePath(string path)
    {
        var name = Path.GetFileName(path);

        if (name.Length != ShortLength + NoteExtension.Length) return false;
        if (!name.EndsWith(NoteExtension, StringComparison.Ordinal)) return false;

        foreach (var c in name.AsSpan(0, ShortLength))
        {
            if (!(c is >= '0' and <= '9' || c is >= 'a' and <= 'f'))
            {
                return false;
            }
        }

        return true;
    }
}