using System.Globalization;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Media;
using System.Xml;
using System.Xml.Linq;
using EasyNote.Features.Drawing;

namespace EasyNote.Features.Storage;

/// <summary>
/// 单页 notes 的 XML 序列化 / 反序列化。
/// 与文件名无关，调用方负责算哈希、命名、塞进 zip。
/// </summary>
public static class EnfNoteSerializer
{
    private static readonly XNamespace Ns = "urn:easynote:notes:1";
    public const int Version = 1;

    public static byte[] Serialize(NotePage page, double canvasWidth, double canvasHeight)
    {
        var root = new XElement(Ns + "Note",
            new XAttribute("Version", Version),
            new XAttribute("Width", Fmt(canvasWidth)),
            new XAttribute("Height", Fmt(canvasHeight)));

        foreach (var stroke in page.Strokes)
        {
            var points = string.Join(' ', stroke.Points.Select(p =>
                string.Create(CultureInfo.InvariantCulture, $"{p.X:0.##},{p.Y:0.##}")));

            root.Add(new XElement(Ns + "Stroke",
                new XAttribute("Color",
                    $"#{stroke.Color.A:X2}{stroke.Color.R:X2}{stroke.Color.G:X2}{stroke.Color.B:X2}"),
                new XAttribute("Width", Fmt(stroke.Width)),
                new XAttribute("Points", points)));
        }

        var doc = new XDocument(new XDeclaration("1.0", "utf-8", null), root);

        using var ms = new MemoryStream();
        var settings = new XmlWriterSettings
        {
            Encoding = new UTF8Encoding(false),
            Indent = false,
            OmitXmlDeclaration = false
        };

        using (var writer = XmlWriter.Create(ms, settings))
        {
            doc.Save(writer);
        }

        return ms.ToArray();
    }

    public static NotePage Deserialize(byte[] content)
    {
        using var ms = new MemoryStream(content);
        var root = XDocument.Load(ms).Root
            ?? throw new InvalidDataException("notes 缺少根节点。");

        var version = (int?)root.Attribute("Version");

        if (version is null || version > Version)
        {
            throw new InvalidDataException($"notes 版本 {version?.ToString() ?? "未知"} 过新，无法解析。");
        }

        var strokes = new List<Stroke>();

        foreach (var el in root.Elements(Ns + "Stroke"))
        {
            var color = ParseColor((string?)el.Attribute("Color") ?? "#FF000000");
            var width = (double?)el.Attribute("Width") ?? 4;
            var pts = ParsePoints((string?)el.Attribute("Points") ?? "");

            if (pts.Count > 0)
            {
                strokes.Add(new Stroke(pts, color, width));
            }
        }

        var page = new NotePage();
        page.Load(strokes);
        return page;
    }

    private static string Fmt(double v) => v.ToString("0.##", CultureInfo.InvariantCulture);

    private static Color ParseColor(string s)
    {
        if (s.Length == 9 && s[0] == '#')
        {
            try
            {
                var a = Convert.ToByte(s.Substring(1, 2), 16);
                var r = Convert.ToByte(s.Substring(3, 2), 16);
                var g = Convert.ToByte(s.Substring(5, 2), 16);
                var b = Convert.ToByte(s.Substring(7, 2), 16);
                return Color.FromArgb(a, r, g, b);
            }
            catch
            {
                return Colors.Black;
            }
        }

        return Colors.Black;
    }

    private static List<Point> ParsePoints(string s)
    {
        var list = new List<Point>();
        if (string.IsNullOrWhiteSpace(s)) return list;

        foreach (var token in s.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            var comma = token.IndexOf(',');
            if (comma <= 0) continue;

            if (double.TryParse(token.AsSpan(0, comma), NumberStyles.Float,
                    CultureInfo.InvariantCulture, out var x) &&
                double.TryParse(token.AsSpan(comma + 1), NumberStyles.Float,
                    CultureInfo.InvariantCulture, out var y))
            {
                list.Add(new Point(x, y));
            }
        }

        return list;
    }
}