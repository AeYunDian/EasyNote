using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Text;
using System.Xml;
using System.Xml.Linq;
using EasyNote.Features.Drawing;

namespace EasyNote.Features.Storage;

/// <summary>
/// .enf 包（zip）读写。结构与 PPT/OPC 类似，但不依赖 System.IO.Packaging。
///
/// 包结构：
///   [Content_Types].xml  每个 Part 一条 Override
///   [Hashs].xml          notes 文件的短哈希清单（只存 notes 的哈希）
///   Meta.xml             EngineVersion(int, 用于解析) + LastEditedAppVersion(string, 只写)
///   Pages.xml            每页 → notes 路径
///   notes/{hash16}.xml   每页笔记，名称由内容 SHA256 前 16 位小写决定
/// </summary>
public static class EnfPackage
{
    public const string Extension = ".enf";

    /// <summary>enf 引擎版本，整数。升级格式时 +1；读端只比较 int。</summary>
    public const int EngineVersion = 1;

    private const long MaxUnpacked = 512L * 1024 * 1024;

    private static readonly XNamespace CtNs = "http://schemas.openxmlformats.org/package/2006/content-types";
    private static readonly XNamespace MetaNs = "urn:easynote:meta:1";
    private static readonly XNamespace PagesNs = "urn:easynote:pages:1";
    private static readonly XNamespace HashsNs = "urn:easynote:hashs:1";

    private sealed record PageEntry(int Index, string Name, byte[] Bytes);

    // ---------------------------------------------------------------- Save

    public static void Save(string path, NoteDocument doc, DocumentMetadata meta)
    {
        if (doc.Pages.Count == 0)
        {
            throw new InvalidOperationException("文档至少需要一页。");
        }

        meta.ModifiedUtc = DateTime.UtcNow;

        // 1) 逐页序列化 + 哈希命名
        var pages = new List<PageEntry>(doc.Pages.Count);

        for (var i = 0; i < doc.Pages.Count; i++)
        {
            var bytes = EnfNoteSerializer.Serialize(doc.Pages[i], meta.CanvasWidth, meta.CanvasHeight);
            var name = EnfHashing.ShortHash(bytes) + EnfHashing.NoteExtension;
            pages.Add(new PageEntry(i, name, bytes));
        }

        // 2) 同名去重（内容相同的页共享一份 notes 文件）
        var unique = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        foreach (var p in pages)
        {
            unique.TryAdd(p.Name, p.Bytes);
        }

        var tmp = path + ".tmp";

        try
        {
            using (var fs = new FileStream(tmp, FileMode.Create, FileAccess.Write))
            using (var zip = new ZipArchive(fs, ZipArchiveMode.Create))
            {
                WriteXml(zip, "[Content_Types].xml", BuildContentTypes(unique.Keys.ToList()));
                WriteXml(zip, "Meta.xml", BuildMeta(meta));
                WriteXml(zip, "Pages.xml", BuildPages(pages));
                WriteXml(zip, "[Hashs].xml", BuildHashs(pages));

                foreach (var kvp in unique)
                {
                    var entry = zip.CreateEntry("notes/" + kvp.Key, CompressionLevel.Optimal);
                    using var es = entry.Open();
                    es.Write(kvp.Value, 0, kvp.Value.Length);
                }
            }

            File.Move(tmp, path, overwrite: true);
        }
        catch
        {
            TryDelete(tmp);
            throw;
        }
    }

    // ---------------------------------------------------------------- Load

    public static (NoteDocument Doc, DocumentMetadata Meta) Load(string path)
    {
        using var fs = new FileStream(path, FileMode.Open, FileAccess.Read);
        using var zip = new ZipArchive(fs, ZipArchiveMode.Read);

        // zip bomb 防护
        long total = 0;
        foreach (var e in zip.Entries)
        {
            total += e.Length;
            if (total > MaxUnpacked)
            {
                throw new InvalidDataException("文件解压后体积异常，已拒绝加载。");
            }
        }

        var entries = new Dictionary<string, ZipArchiveEntry>(StringComparer.Ordinal);
        foreach (var e in zip.Entries)
        {
            entries[e.FullName] = e;
        }

        // 元数据：EngineVersion 决定能不能读；LastEditedAppVersion 刻意不读
        var (meta, fileEngine) = ReadMeta(ReadEntry(entries, "Meta.xml"));

        if (fileEngine > EngineVersion)
        {
            throw new InvalidDataException(
                $"文件使用 enf 引擎 v{fileEngine}，当前仅支持到 v{EngineVersion}。请升级 EasyNote。");
        }

        var pageRefs = ReadPages(ReadEntry(entries, "Pages.xml"));
        var hashes = ReadHashs(ReadEntry(entries, "[Hashs].xml"));

        var doc = new NoteDocument();
        doc.Pages.Clear();

        foreach (var r in pageRefs)
        {
            if (!EnfHashing.IsValidNotePath(r.NotePath))
            {
                throw new InvalidDataException("Pages.xml 中存在非法笔记路径：" + r.NotePath);
            }

            var bytes = ReadEntry(entries, r.NotePath);

            if (hashes.TryGetValue(r.NotePath, out var expected) &&
                !string.Equals(EnfHashing.ShortHash(bytes), expected, StringComparison.Ordinal))
            {
                throw new InvalidDataException("笔记完整性校验失败：" + r.NotePath);
            }

            doc.Pages.Add(EnfNoteSerializer.Deserialize(bytes));

            if (doc.Pages.Count >= NoteDocument.MaxPages) break;
        }

        if (doc.Pages.Count == 0)
        {
            doc.Pages.Add(new NotePage());
        }

        return (doc, meta);
    }

    // ---------------------------------------------------------------- 构建 XML

    private static XDocument BuildContentTypes(List<string> noteNames)
    {
        var root = new XElement(CtNs + "Types",
            new XElement(CtNs + "Default",
                new XAttribute("Extension", "xml"),
                new XAttribute("ContentType", "application/xml")),
            new XElement(CtNs + "Override",
                new XAttribute("PartName", "/Meta.xml"),
                new XAttribute("ContentType", "application/vnd.easynote.meta+xml")),
            new XElement(CtNs + "Override",
                new XAttribute("PartName", "/Pages.xml"),
                new XAttribute("ContentType", "application/vnd.easynote.pages+xml")),
            new XElement(CtNs + "Override",
                new XAttribute("PartName", "/[Hashs].xml"),
                new XAttribute("ContentType", "application/vnd.easynote.hashs+xml")));

        // 每个 notes 一条 Override（与 PPT 对 slide*.xml 的处理一致）
        foreach (var name in noteNames)
        {
            root.Add(new XElement(CtNs + "Override",
                new XAttribute("PartName", "/notes/" + name),
                new XAttribute("ContentType", "application/vnd.easynote.note+xml")));
        }

        return new XDocument(root);
    }

    private static XDocument BuildMeta(DocumentMetadata meta) => new(
        new XElement(MetaNs + "Meta",
            // 引擎版本：整数，读端只认这个
            new XElement(MetaNs + "EngineVersion", EngineVersion),
            // 上次编辑用的应用版本：带点文本，只写不读
            new XElement(MetaNs + "LastEditedAppVersion", AppVersion()),
            new XElement(MetaNs + "Title", meta.Title),
            new XElement(MetaNs + "Description", meta.Description),
            new XElement(MetaNs + "Author", meta.Author),
            new XElement(MetaNs + "CreatedUtc", XmlConvert.ToString(meta.CreatedUtc, XmlDateTimeSerializationMode.Utc)),
            new XElement(MetaNs + "ModifiedUtc", XmlConvert.ToString(meta.ModifiedUtc, XmlDateTimeSerializationMode.Utc)),
            new XElement(MetaNs + "CanvasWidth", meta.CanvasWidth.ToString("0.##", CultureInfo.InvariantCulture)),
            new XElement(MetaNs + "CanvasHeight", meta.CanvasHeight.ToString("0.##", CultureInfo.InvariantCulture))));

    private static XDocument BuildPages(List<PageEntry> pages) => new(
        new XElement(PagesNs + "Pages",
            pages.Select(p => new XElement(PagesNs + "Page",
                new XAttribute("Index", p.Index),
                new XAttribute("Note", "notes/" + p.Name)))));

    private static XDocument BuildHashs(List<PageEntry> pages) => new(
        new XElement(HashsNs + "Hashs",
            new XAttribute("Algorithm", "SHA256"),
            new XAttribute("Length", EnfHashing.ShortLength),
            pages.Select(p => new XElement(HashsNs + "Note",
                new XAttribute("Path", "notes/" + p.Name),
                new XAttribute("Hash", Path.GetFileNameWithoutExtension(p.Name))))));

    // ---------------------------------------------------------------- 解析 XML

    /// <summary>返回 (元数据, 引擎版本)。LastEditedAppVersion 故意不读。</summary>
    private static (DocumentMetadata Meta, int EngineVersion) ReadMeta(byte[] bytes)
    {
        var root = XDocument.Load(new MemoryStream(bytes)).Root
            ?? throw new InvalidDataException("Meta.xml 缺少根节点。");

        string? S(string name) => (string?)root.Element(MetaNs + name);
        double? D(string name) =>
            double.TryParse(S(name), NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : null;

        if (!int.TryParse(S("EngineVersion"), NumberStyles.Integer,
                CultureInfo.InvariantCulture, out var engine) || engine <= 0)
        {
            throw new InvalidDataException("Meta.xml 缺少合法的 EngineVersion。");
        }

        var meta = new DocumentMetadata
        {
            Title = S("Title") ?? "未命名笔记",
            Description = S("Description") ?? "",
            Author = S("Author") ?? "",
            CreatedUtc = ParseUtc(S("CreatedUtc")),
            ModifiedUtc = ParseUtc(S("ModifiedUtc")),
            CanvasWidth = D("CanvasWidth") ?? 1920,
            CanvasHeight = D("CanvasHeight") ?? 1080
        };

        return (meta, engine);
    }

    private static List<(string NotePath, int Index)> ReadPages(byte[] bytes)
    {
        var root = XDocument.Load(new MemoryStream(bytes)).Root
            ?? throw new InvalidDataException("Pages.xml 缺少根节点。");

        var list = new List<(string NotePath, int Index)>();
        var fallback = 0;

        foreach (var el in root.Elements(PagesNs + "Page"))
        {
            var note = (string?)el.Attribute("Note");
            if (string.IsNullOrEmpty(note)) continue;

            // 缺失/非法的 Index 用文档序兜底，保证排序时仍有相对顺序
            var index = (int?)el.Attribute("Index") ?? fallback;
            list.Add((note, index));
            fallback++;
        }

        // Pages.xml 的 Index 才是权威页序，文档顺序不可信
        // LINQ OrderBy 是稳定排序：Index 重复时保留文档序
        return list.OrderBy(p => p.Index).ToList();
    }

    private static Dictionary<string, string> ReadHashs(byte[] bytes)
    {
        var root = XDocument.Load(new MemoryStream(bytes)).Root
            ?? throw new InvalidDataException("[Hashs].xml 缺少根节点。");

        var dict = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var el in root.Elements(HashsNs + "Note"))
        {
            var path = (string?)el.Attribute("Path");
            var hash = (string?)el.Attribute("Hash");
            if (!string.IsNullOrEmpty(path) && !string.IsNullOrEmpty(hash))
            {
                dict[path] = hash;
            }
        }

        return dict;
    }

    private static DateTime ParseUtc(string? s)
    {
        if (string.IsNullOrEmpty(s)) return DateTime.UtcNow;
        try { return XmlConvert.ToDateTime(s, XmlDateTimeSerializationMode.Utc); }
        catch { return DateTime.UtcNow; }
    }

    // ---------------------------------------------------------------- 工具

    private static byte[] ReadEntry(Dictionary<string, ZipArchiveEntry> entries, string name)
    {
        if (!entries.TryGetValue(name, out var entry))
        {
            throw new InvalidDataException("文件损坏：" + name);
        }

        using var s = entry.Open();
        using var ms = new MemoryStream();
        s.CopyTo(ms);
        return ms.ToArray();
    }

    private static void WriteXml(ZipArchive zip, string name, XDocument doc)
    {
        var entry = zip.CreateEntry(name, CompressionLevel.Optimal);

        using var s = entry.Open();
        var settings = new XmlWriterSettings
        {
            Encoding = new UTF8Encoding(false),
            Indent = true
        };

        using var writer = XmlWriter.Create(s, settings);
        doc.Save(writer);
    }

    private static string AppVersion() =>
        Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "1.0.0";

    private static void TryDelete(string path)
    {
        try
        {
            if (File.Exists(path)) File.Delete(path);
        }
        catch
        {
            // 忽略
        }
    }
}