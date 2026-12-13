using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.RegularExpressions;
using LanzouCli;

internal static class Program
{
    private const string Help = """
        蓝奏云直链解析（.NET 8 控制台）

        用法:
          lanzou <分享链接> [-p 密码] [--tools] [-v]          解析单个文件直链
          lanzou -f <文件夹链接> [-p 密码] [-n 页数] [--with-links] [--json] [-v]

        参数:
          -p, --password <密码>   提取密码
          -f, --folder            强制按“文件夹”处理（链接以 /b 开头时也会自动识别）
          -n, --pages <数量>      文件夹最多翻多少页，默认 100
          --with-links            文件夹模式下逐个解析每个文件的直链（较慢）
          --tools                 追加“普通下载”通道参数 &toolsdown
          --json                  文件夹模式输出 JSON
          -v, --verbose           把每一步的诊断信息打到 stderr
          -h, --help              显示本帮助

        示例:
          lanzou https://tres.lanzouq.com/i9Ibd3cuuv4b
          lanzou https://tres.lanzouq.com/ihq1L3cuuw7a -p fs33 -v
          lanzou -f https://tres.lanzouq.com/b0c8i6wb --json

        退出码: 0 成功 / 1 失败 / 2 用法错误
        """;

    private static async Task<int> Main(string[] args)
    {
        if (args.Length == 0)
        {
            Console.Error.WriteLine(Help);
            return 2;
        }

        if (args.Any(a => a is "-h" or "--help" or "/?"))
        {
            Console.WriteLine(Help);
            return 0;
        }

        string? url = null;
        string? password = null;
        var maxPages = 100;
        bool folder = false, verbose = false, withLinks = false, jsonOutput = false, tools = false;

        for (var i = 0; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "-p" or "--password":
                    password = Next(args, ref i);
                    if (password is null) return Usage("缺少 --password 的值");
                    break;

                case "-f" or "--folder":
                    folder = true;
                    break;

                case "-n" or "--pages":
                    if (!int.TryParse(Next(args, ref i), out maxPages) || maxPages <= 0)
                        return Usage("--pages 需要一个正整数");
                    break;

                case "--with-links":
                    withLinks = true;
                    break;

                case "--json":
                    jsonOutput = true;
                    break;

                case "--tools":
                    tools = true;
                    break;

                case "-v" or "--verbose":
                    verbose = true;
                    break;

                default:
                    if (args[i].StartsWith('-'))
                        return Usage($"未知参数: {args[i]}");
                    if (url is not null)
                        return Usage("只能指定一个链接");
                    url = args[i];
                    break;
            }
        }

        if (string.IsNullOrWhiteSpace(url))
            return Usage("缺少分享链接");

        if (!Uri.TryCreate(url, UriKind.Absolute, out var parsed) ||
            (parsed.Scheme != Uri.UriSchemeHttp && parsed.Scheme != Uri.UriSchemeHttps))
            return Usage($"链接格式不对: {url}");

        var options = new LanzouOptions
        {
            MaxFolderPages = maxPages,
            UseToolsDown = tools,
        };

        using var client = new LanzouClient(
            options,
            verbose ? (msg => Console.Error.WriteLine(msg)) : null);

        try
        {
            if (!folder) folder = LooksLikeFolder(parsed);

            if (!folder)
            {
                var link = await client.GetDirectLinkAsync(url, password, tools);
                Console.WriteLine(link);
                return 0;
            }

            var files = await client.GetFolderFilesAsync(url, password, maxPages);
            if (files.Count == 0)
            {
                Console.Error.WriteLine("文件夹是空的，或者没有解析到任何条目。");
                return 1;
            }

            if (jsonOutput)
            {
                var payload = files.Select(f => new
                {
                    id = f.Id,
                    name = f.Name,
                    size = f.Size,
                    time = f.Time,
                });
                Console.WriteLine(JsonSerializer.Serialize(payload, new JsonSerializerOptions
                {
                    WriteIndented = true,
                    Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
                }));
                return 0;
            }

            Console.WriteLine($"{"外链ID",-16} {"大小",-10} {"上传时间",-12} 文件名");
            Console.WriteLine(new string('-', 72));

            foreach (var file in files)
            {
                Console.WriteLine($"{file.Id,-16} {file.Size,-10} {file.Time,-12} {file.Name}");

                if (!withLinks) continue;

                try
                {
                    var shareUrl = $"{parsed.Scheme}://{parsed.Host}/{file.Id}";
                    var link = await client.GetDirectLinkAsync(shareUrl, password, tools);
                    Console.WriteLine($"{"",-42}↳ {link}");
                }
                catch (LanzouException ex)
                {
                    Console.Error.WriteLine($"    解析 {file.Id} 失败: {ex.Message}");
                }

                // 温柔一点，别把接口打崩
                await Task.Delay(800);
            }

            Console.Error.WriteLine($"共 {files.Count} 个文件。");
            return 0;
        }
        catch (LanzouException ex)
        {
            Console.Error.WriteLine($"失败: {ex.Message}");
            return 1;
        }
        catch (OperationCanceledException)
        {
            Console.Error.WriteLine("已取消。");
            return 1;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"异常: {ex.GetType().Name}: {ex.Message}");
            return 1;
        }
    }

    private static string? Next(string[] args, ref int i) =>
        i + 1 < args.Length ? args[++i] : null;

    private static int Usage(string reason)
    {
        Console.Error.WriteLine($"参数错误: {reason}");
        Console.Error.WriteLine(Help);
        return 2;
    }

    /// <summary>蓝奏云文件外链路径是 /iXXXX，文件夹是 /bXXXX。</summary>
    private static bool LooksLikeFolder(Uri uri)
    {
        var m = Regex.Match(uri.AbsolutePath, @"/([A-Za-z])([0-9A-Za-z]+)/?$");
        return m.Success && m.Groups[1].Value.Equals("b", StringComparison.OrdinalIgnoreCase);
    }
}
