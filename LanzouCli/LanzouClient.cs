using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace LanzouCli;

/// <summary>业务异常：调用方只打印 Message 即可。</summary>
public sealed class LanzouException : Exception
{
    public LanzouException(string message, Exception? inner = null) : base(message, inner) { }
}

/// <summary>文件夹里的一个条目。</summary>
public sealed record LanzouFile(string Id, string Name, string Size, string Time);

/// <summary>一次解析所需的全部参数。</summary>
internal sealed record DownloadTicket(
    string Sign,
    string WebSignKey,
    string? Domain1,
    string? Domain2,
    bool KillDns);

public sealed class LanzouOptions
{
    public string DesktopUserAgent { get; init; } =
        "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) " +
        "Chrome/126.0.0.0 Safari/537.36";

    /// <summary>文件夹列表接口按移动端 UA 才返回稳定结构。</summary>
    public string MobileUserAgent { get; init; } =
        "Mozilla/5.0 (Linux; U; Android 8.1.0; zh-cn; Redmi 6 Pro Build/OPM1.171019.019) " +
        "AppleWebKit/537.36 (KHTML, like Gecko) Version/4.0 Chrome/61.0.3163.128 " +
        "Mobile Safari/537.36 XiaoMi/MiuiBrowser/9.8.7";

    public int TimeoutSeconds { get; init; } = 20;
    public int MaxFolderPages { get; init; } = 100;
    public bool UseToolsDown { get; init; }
}

public sealed class LanzouClient : IDisposable
{
    private readonly LanzouOptions _opt;
    private readonly HttpClient _follow;      // 自动跟随重定向
    private readonly HttpClient _noRedirect;  // 不跟随，用来读 302 的 Location
    private readonly Action<string> _log;

    public LanzouClient(LanzouOptions? options = null, Action<string>? logger = null)
    {
        _opt = options ?? new LanzouOptions();
        _log = logger ?? (_ => { });
        var jar = new CookieContainer();
        _follow = CreateClient(jar, allowRedirect: true);
        _noRedirect = CreateClient(jar, allowRedirect: false);
    }

    private HttpClient CreateClient(CookieContainer jar, bool allowRedirect)
    {
        var handler = new HttpClientHandler
        {
            AllowAutoRedirect = allowRedirect,
            AutomaticDecompression = DecompressionMethods.All,
            CookieContainer = jar,
            UseCookies = true,
        };

        var client = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(_opt.TimeoutSeconds) };
        client.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", _opt.DesktopUserAgent);
        client.DefaultRequestHeaders.TryAddWithoutValidation("Accept",
            "text/html,application/xhtml+xml,application/xml;q=0.9,image/avif,image/webp,*/*;q=0.8");
        client.DefaultRequestHeaders.TryAddWithoutValidation("Accept-Language", "zh-CN,zh;q=0.9,en;q=0.8");
        return client;
    }

    // ───────────────────────────── 公开入口 ─────────────────────────────

    /// <summary>文件分享链接 → 直链。失败抛 LanzouException。</summary>
    public async Task<string> GetDirectLinkAsync(
        string shareUrl,
        string? password = null,
        bool? useToolsDown = null,
        CancellationToken ct = default)
    {
        var tools = useToolsDown ?? _opt.UseToolsDown;

        var (html, finalUri) = await GetHtmlAsync(_follow, shareUrl, null, _opt.DesktopUserAgent, ct);
        _log($"[1] 分享页: {finalUri}  (HTML {html.Length} 字节)");

        var iframeSrc = FindIframeSrc(html);
        if (string.IsNullOrWhiteSpace(iframeSrc))
        {
            _log("[2] 页面里没有 ifr2 iframe，按“有密码”流程处理");
            if (string.IsNullOrWhiteSpace(password))
                throw new LanzouException("这个链接没有直接的下载 iframe，通常表示需要提取密码；请用 -p 传入。");

            return await GetDirectLinkByPasswordAsync(finalUri.ToString(), password, tools, ct);
        }

        var iframeUrl = new Uri(finalUri, iframeSrc).ToString();
        _log($"[2] iframe: {iframeUrl}");

        var (iframeHtml, _) = await GetHtmlAsync(_follow, iframeUrl, finalUri.ToString(), _opt.DesktopUserAgent, ct);
        var ticket = ParseTicket(iframeHtml);
        _log($"[3] sign={Preview(ticket.Sign)}  websignkey={ticket.WebSignKey}  " +
             $"kdns={(ticket.KillDns ? "1" : "0")}");
        _log($"    domain1={ticket.Domain1 ?? "(空)"}");
        _log($"    domain2={ticket.Domain2 ?? "(空)"}");

        var (payload, killDnsUsed) = await DownProcessAsync(ticket, iframeUrl, ct);
        _log($"[4] downprocess OK (kd={(killDnsUsed ? "1" : "0")})");

        var candidates = BuildFileUrlCandidates(payload, killDnsUsed);
        _log($"[5] 下载页: {candidates[0]}");

        var link = await ResolveLocationAsync(candidates, iframeUrl, ct);
        if (tools && !link.Contains("toolsdown", StringComparison.OrdinalIgnoreCase))
        {
            // “普通下载”通道的尾巴，部分镜像需要它才会给非 P2P 直链
            link = link + (link.Contains('?') ? "&" : "?") + "toolsdown";
        }

        return link;
    }

    /// <summary>文件夹分享链接 → 文件列表（自动翻页）。</summary>
    public async Task<IReadOnlyList<LanzouFile>> GetFolderFilesAsync(
        string folderUrl,
        string? password = null,
        int? maxPages = null,
        CancellationToken ct = default)
    {
        var limit = Math.Max(1, maxPages ?? _opt.MaxFolderPages);

        var (html, finalUri) = await GetHtmlAsync(_follow, folderUrl, null, _opt.MobileUserAgent, ct);
        _log($"[1] 文件夹页: {finalUri}  (HTML {html.Length} 字节)");

        // 页面的提交参数长这样（t/k 的值是"变量名"，真值在 var xxx = '…' 里）：
        //   data : { 'lx':2, 'fid':279821, 'uid':'223333', 'puid':'BDZQ…',
        //            'pg':pgs, 'rep':'0', 't':ib0egb, 'k':_gyqi4, 'up':1 }
        var blockMatch = Regex.Match(
            html,
            @"data\s*:\s*\{([^}]*'fid'[^}]*)\}",
            RegexOptions.Singleline | RegexOptions.IgnoreCase);

        if (!blockMatch.Success)
            throw new LanzouException("文件夹页里找不到 filemoreajax 的提交参数，模板可能变了。");

        var block = blockMatch.Groups[1].Value;
        var lx = Field(block, "lx") ?? "0";
        var fid = Field(block, "fid") ?? throw new LanzouException("文件夹页里找不到 fid，模板可能变了。");
        var uid = Field(block, "uid") ?? "";
        var puid = Field(block, "puid") ?? "";
        var rep = Field(block, "rep") ?? "0";
        var up = Field(block, "up") ?? "1";

        var t = ResolveToken(block, html, "t")
                ?? throw new LanzouException("文件夹页里找不到 t 令牌，模板可能变了。");
        var k = ResolveToken(block, html, "k")
                ?? throw new LanzouException("文件夹页里找不到 k 令牌，模板可能变了。");

        var ajaxPath = Grab(html, @"url\s*:\s*'([^']*filemoreajax[^']*)'")
                       ?? $"/filemoreajax.php?file={fid}";
        var api = new Uri(finalUri, ajaxPath).ToString();

        var firstPage = int.TryParse(Grab(html, @"pgs\s*=\s*(\d+)"), out var p0) && p0 > 0 ? p0 : 1;

        _log($"[2] lx={lx} fid={fid} 起始页={firstPage} uid={uid} puid={Preview(puid)}");
        _log($"    t={t}  k={Preview(k)}");

        var result = new List<LanzouFile>();

        for (var page = firstPage; page < firstPage + limit; page++)
        {
            var form = new Dictionary<string, string>
            {
                ["lx"] = lx,
                ["fid"] = fid,
                ["uid"] = uid,
                ["puid"] = puid,
                ["pg"] = page.ToString(),
                ["rep"] = rep,
                ["t"] = t,
                ["k"] = k,
                ["up"] = up,
            };
            if (!string.IsNullOrEmpty(password)) form["pwd"] = password;

            var json = await PostFormAsync(api, form, finalUri.ToString(), ct);

            var zt = GetString(json, "zt");
            if (zt != "1")
            {
                var info = GetString(json, "inf") ?? GetString(json, "info") ?? "";
                if (page == firstPage)
                    throw new LanzouException($"文件夹接口返回 zt={zt}（{info}）。密码错误，或 t/k 已过期。");
                _log($"    第 {page} 页返回 zt={zt}，翻页结束");
                break;
            }

            if (!json.TryGetProperty("text", out var arr) ||
                arr.ValueKind != JsonValueKind.Array ||
                arr.GetArrayLength() == 0)
            {
                _log($"    第 {page} 页没有条目，翻页结束");
                break;
            }

            foreach (var item in arr.EnumerateArray())
            {
                result.Add(new LanzouFile(
                    GetString(item, "id") ?? "",
                    GetString(item, "name_all") ?? GetString(item, "name") ?? "",
                    GetString(item, "size") ?? "",
                    GetString(item, "time") ?? ""));
            }

            _log($"    第 {page} 页 +{arr.GetArrayLength()} 条，累计 {result.Count}");
        }

        return result;
    }

    // ───────────────────────────── 有密码流程 ─────────────────────────────

    /// <summary>
    /// 密码页的真实逻辑（取自页面 down_p()）：
    ///   POST https://apifile.woozooo.com/ajaxfile.php?file=&lt;fid&gt;
    ///   data : { 'action':'downprocess', 'sign':isngis, 'kd':kdns, 'p':密码 }
    /// 注意是 p 不是 pwd，接口是 ajaxfile.php 不是 ajaxm.php。
    /// </summary>
    private async Task<string> GetDirectLinkByPasswordAsync(
        string shareUrl, string password, bool tools, CancellationToken ct)
    {
        var (html, finalUri) = await GetHtmlAsync(_follow, shareUrl, null, _opt.DesktopUserAgent, ct);

        var fid = Grab(html, @"var\s+fid\s*=\s*(\d+)")
                  ?? Grab(html, @"ajax(?:m|file)\.php\?file=(\d+)")
                  ?? Grab(html, "\"fid\"\\s*:\\s*\"?(\\d+)")
                  ?? throw new LanzouException("密码页里找不到 fid。");

        // sign 也是"变量名 → 真值"的间接引用
        var blockMatch = Regex.Match(
            html,
            @"data\s*:\s*\{([^}]*'sign'[^}]*)\}",
            RegexOptions.Singleline | RegexOptions.IgnoreCase);

        if (!blockMatch.Success)
            throw new LanzouException("密码页里找不到提交参数（data : { … }），模板可能变了。");

        var block = blockMatch.Groups[1].Value;
        var sign = ResolveToken(block, html, "sign")
                   ?? throw new LanzouException("密码页里找不到 sign 令牌。");
        var kd = ResolveToken(block, html, "kd") ?? "1";

        var apiPath = Grab(html, @"url\s*:\s*'([^']*ajaxfile\.php[^']*)'")
                      ?? $"/ajaxfile.php?file={fid}";
        var api = new Uri(finalUri, apiPath).ToString();

        _log($"[2] 密码接口: {api}  fid={fid}  sign={Preview(sign)}  kd={kd}");

        var json = await PostFormAsync(api, new Dictionary<string, string>
        {
            ["action"] = "downprocess",
            ["sign"] = sign,
            ["kd"] = kd,
            ["p"] = password,
        }, finalUri.ToString(), ct);

        var zt = GetString(json, "zt");
        if (zt != "1")
        {
            var info = GetString(json, "inf") ?? GetString(json, "info") ?? "";
            throw new LanzouException($"无法下载：{info}（zt={zt}）。密码不对，或该文件已被取消分享。");
        }

        _log($"[3] 密码校验通过：{GetString(json, "inf")}");

        var candidates = BuildFileUrlCandidates(json, killDns: kd != "0");
        var link = await ResolveLocationAsync(candidates, finalUri.ToString(), ct);
        if (tools && !link.Contains("toolsdown", StringComparison.OrdinalIgnoreCase))
            link += (link.Contains('?') ? "&" : "?") + "toolsdown";
        return link;
    }

    // ───────────────────────────── 各步骤 ─────────────────────────────

    private async Task<(JsonElement Json, bool KillDns)> DownProcessAsync(
        DownloadTicket ticket, string referer, CancellationToken ct)
    {
        var endpoints = new[] { ticket.Domain1, ticket.Domain2 }
            .Where(s => !string.IsNullOrWhiteSpace(s))
            .Select(s => s!.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (endpoints.Count == 0)
            throw new LanzouException("iframe 页里没有 domain1/domain2，无法换地址。");

        string? lastError = null;

        // 第一轮 kd=1（正常网络）；失败第二轮 kd=0（模拟检测到 DNS 劫持）
        foreach (var kd in new[] { true, false })
        {
            foreach (var endpoint in endpoints)
            {
                try
                {
                    var json = await PostFormAsync(endpoint, new Dictionary<string, string>
                    {
                        ["action"] = "downprocess",
                        ["websignkey"] = ticket.WebSignKey,
                        ["signs"] = ticket.WebSignKey,
                        ["sign"] = ticket.Sign,
                        ["websign"] = "",
                        ["kd"] = kd ? "1" : "0",
                        ["ves"] = "1",
                    }, referer, ct);

                    var zt = GetString(json, "zt");
                    if (zt == "1") return (json, kd);

                    lastError = $"zt={zt} info={GetString(json, "inf") ?? GetString(json, "info") ?? "(无)"}";
                    _log($"    {endpoint} kd={(kd ? 1 : 0)} → {lastError}");
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    lastError = $"{endpoint} 请求失败: {ex.Message}";
                    _log($"    {lastError}");
                }
            }
        }

        throw new LanzouException($"换地址失败（{lastError}）。若日志显示 sign 校验失败，说明 sign 有生命周期，重新解析即可。");
    }

    /// <summary>dom + "/file/" + url，并准备一个绕过 DNS 的备用主机。</summary>
    private List<string> BuildFileUrlCandidates(JsonElement payload, bool killDns)
    {
        var dom = GetString(payload, "dom");
        var path = GetString(payload, "url");

        if (string.IsNullOrWhiteSpace(path))
            throw new LanzouException("接口没有返回 url 字段。");
        if (path.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
            path.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            return new List<string> { path };

        var list = new List<string>();
        // 页面的逻辑：kdns==0 时强制钉到这条 OSS 主机（非标端口，绕过 DNS 污染）
        if (!killDns) list.Add(Join("https://developer2oss.lanzouc.com:661", path));

        if (!string.IsNullOrWhiteSpace(dom))
        {
            var normal = Join(dom!, path);
            if (!list.Contains(normal)) list.Add(normal);
        }

        if (list.Count == 0) throw new LanzouException("接口返回的 dom 为空。");

        // 兜底再放一份 661，防止服务端给的 dom 在本地不可达
        var oss = Join("https://developer2oss.lanzouc.com:661", path);
        if (!list.Contains(oss)) list.Add(oss);

        return list;

        static string Join(string host, string p) => host.TrimEnd('/') + "/file/" + p.TrimStart('/');
    }

    private async Task<string> ResolveLocationAsync(
        List<string> candidates, string referer, CancellationToken ct)
    {
        string? lastError = null;

        foreach (var candidate in candidates)
        {
            try
            {
                using var req = new HttpRequestMessage(HttpMethod.Get, candidate);
                req.Headers.Referrer = new Uri(referer);
                req.Headers.TryAddWithoutValidation("User-Agent", _opt.DesktopUserAgent);

                using var resp = await _noRedirect.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, ct);
                var code = (int)resp.StatusCode;

                var location = resp.Headers.Location;
                if (location is not null)
                {
                    // 用 AbsoluteUri 而不是 ToString()：后者会把中文还原成原字符，
                    // 粘到别的命令行工具里容易因为非 ASCII 出问题。
                    var absolute = location.IsAbsoluteUri
                        ? location.AbsoluteUri
                        : new Uri(new Uri(candidate), location).AbsoluteUri;
                    _log($"    {code} → Location 拿到直链");
                    return absolute;
                }

                if (resp.StatusCode == HttpStatusCode.OK)
                {
                    // 少数情况下直接 200 返回文件本身
                    if (resp.Content.Headers.ContentDisposition is not null)
                    {
                        _log("    200 + Content-Disposition，本地址就是直链");
                        return candidate;
                    }

                    var body = await resp.Content.ReadAsStringAsync(ct);
                    var jump = Grab(body, @"(?:location(?:\.href)?|window\.open)\s*[=(]\s*['""](https?://[^'""]+)");
                    if (!string.IsNullOrEmpty(jump))
                    {
                        _log("    200 + 页面跳转脚本，取出直链");
                        return jump;
                    }

                    lastError = $"HTTP {code} 但没有 Location，返回内容开头: {Snippet(body)}";
                }
                else
                {
                    lastError = $"HTTP {code}（{resp.ReasonPhrase}）";
                }

                _log($"    {candidate} → {lastError}");
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                lastError = $"{candidate} 请求失败: {ex.Message}";
                _log($"    {lastError}");
            }
        }

        throw new LanzouException($"没能从下载页拿到 Location：{lastError}");
    }

    // ───────────────────────────── HTTP / 解析工具 ─────────────────────────────

    private async Task<(string Html, Uri FinalUri)> GetHtmlAsync(
        HttpClient client, string url, string? referer, string ua, CancellationToken ct)
    {
        using var req = new HttpRequestMessage(HttpMethod.Get, url);
        if (referer is not null) req.Headers.Referrer = new Uri(referer);
        req.Headers.TryAddWithoutValidation("User-Agent", ua);

        using var resp = await client.SendAsync(req, HttpCompletionOption.ResponseContentRead, ct);
        resp.EnsureSuccessStatusCode();

        var bytes = await resp.Content.ReadAsByteArrayAsync(ct);
        var text = DecodeText(bytes, resp.Content.Headers.ContentType?.CharSet);
        return (text, resp.RequestMessage?.RequestUri ?? new Uri(url));
    }

    private async Task<JsonElement> PostFormAsync(
        string url, Dictionary<string, string> form, string referer, CancellationToken ct)
    {
        using var req = new HttpRequestMessage(HttpMethod.Post, url)
        {
            Content = new FormUrlEncodedContent(form),
        };
        req.Headers.Referrer = new Uri(referer);
        req.Headers.TryAddWithoutValidation("User-Agent", _opt.DesktopUserAgent);
        req.Headers.TryAddWithoutValidation("X-Requested-With", "XMLHttpRequest");

        using var resp = await _follow.SendAsync(req, HttpCompletionOption.ResponseContentRead, ct);
        var bytes = await resp.Content.ReadAsByteArrayAsync(ct);
        var text = DecodeText(bytes, resp.Content.Headers.ContentType?.CharSet);

        if (!resp.IsSuccessStatusCode)
            throw new LanzouException($"HTTP {(int)resp.StatusCode}（{resp.ReasonPhrase}）: {Snippet(text)}");

        try
        {
            using var doc = JsonDocument.Parse(text);
            return doc.RootElement.Clone();
        }
        catch (JsonException)
        {
            throw new LanzouException($"接口返回的不是 JSON: {Snippet(text)}");
        }
    }

    private static string DecodeText(byte[] bytes, string? charset)
    {
        if (!string.IsNullOrWhiteSpace(charset))
        {
            try { return Encoding.GetEncoding(charset.Trim('"', ' ')).GetString(bytes); }
            catch (ArgumentException) { /* 未知 charset，退回 UTF-8 */ }
        }

        try { return new UTF8Encoding(false, throwOnInvalidBytes: true).GetString(bytes); }
        catch (DecoderFallbackException) { return Encoding.UTF8.GetString(bytes); }
    }

    private static string? FindIframeSrc(string html)
    {
        string? firstAny = null;

        foreach (Match m in Regex.Matches(html, @"<iframe\b[^>]*>", RegexOptions.IgnoreCase))
        {
            var src = ExtractAttribute(m.Value, "src");
            if (string.IsNullOrWhiteSpace(src)) continue;

            if (m.Value.Contains("ifr2", StringComparison.OrdinalIgnoreCase))
                return src;

            firstAny ??= src;
        }

        return firstAny;
    }

    private static string? ExtractAttribute(string tag, string name)
    {
        var m = Regex.Match(
            tag,
            name + @"\s*=\s*(?:""(?<v>[^""]*)""|'(?<v>[^']*)'|(?<v>[^\s>]+))",
            RegexOptions.IgnoreCase);
        return m.Success ? m.Groups["v"].Value : null;
    }

    private static DownloadTicket ParseTicket(string html)
    {
        var sign = Grab(html, @"wp_sign\s*=\s*'([^']+)'");
        if (string.IsNullOrEmpty(sign))
            throw new LanzouException("iframe 页里找不到 wp_sign，蓝奏云的模板可能又变了。");

        var webSignKey = Grab(html, @"ajaxdata\s*=\s*'([^']*)'") ?? string.Empty;
        var domain1 = Grab(html, @"domain1\s*=\s*'([^']*)'");
        var domain2 = Grab(html, @"domain2\s*=\s*'([^']*)'");
        var killDns = Grab(html, @"kdns\s*=\s*(\d+)") is not "0";

        if (string.IsNullOrWhiteSpace(domain1) && string.IsNullOrWhiteSpace(domain2))
        {
            var legacy = Grab(html, @"url\s*:\s*'([^']+)'");
            throw new LanzouException(legacy is null
                ? "iframe 页里没有 domain1/domain2，无法换地址。"
                : $"检测到旧版 ajaxm.php 模板（{legacy}），本工具只实现了新版 ajaxfile.php 流程。");
        }

        return new DownloadTicket(sign, webSignKey, domain1, domain2, killDns);
    }

    /// <summary>
    /// 从 data : { … } 块里取一个字段。值支持 '字面量'、"字面量"、裸数字/标识符。
    /// </summary>
    private static string? Field(string block, string name)
    {
        var pattern = "'" + Regex.Escape(name) + @"'\s*:\s*(?:'([^']*)'|""([^""]*)""|([^,}\s]+))";
        var m = Regex.Match(block, pattern, RegexOptions.IgnoreCase);
        if (!m.Success) return null;

        for (var g = 1; g <= 3; g++)
        {
            if (m.Groups[g].Success && m.Groups[g].Length > 0)
                return m.Groups[g].Value;
        }

        return "";
    }

    /// <summary>
    /// t / k / sign 令牌藏了一层间接引用：页面上是 't':ib0egb，真值在 var ib0egb = '…' 里。
    /// 注意页面常把同一个变量声明两次（var isngis = ''; var isngis = '真值';），
    /// 所以必须取**最后一个非空**赋值，不能取第一个。
    /// </summary>
    private static string? ResolveToken(string block, string fullHtml, string name)
    {
        var raw = Field(block, name);
        if (string.IsNullOrEmpty(raw)) return null;

        // 不是合法标识符 → 已经是字面量
        if (!Regex.IsMatch(raw, @"^[A-Za-z_$][\w$]*$")) return raw;

        var literal = Regex
            .Matches(fullHtml, @"\b" + Regex.Escape(raw) + @"\s*=\s*'([^']*)'",
                RegexOptions.IgnoreCase | RegexOptions.Singleline)
            .Select(m => m.Groups[1].Value)
            .LastOrDefault(v => !string.IsNullOrEmpty(v));

        if (literal is not null) return literal;

        // 也可能是个数字，比如 var kdns =1;
        return Grab(fullHtml, @"\b" + Regex.Escape(raw) + @"\s*=\s*(\d+)");
    }

    private static string? Grab(string text, string pattern)
    {
        var m = Regex.Match(text, pattern, RegexOptions.IgnoreCase | RegexOptions.Singleline);
        return m.Success ? m.Groups[1].Value : null;
    }

    private static string? GetString(JsonElement obj, string name)
    {
        if (obj.ValueKind != JsonValueKind.Object) return null;
        if (!obj.TryGetProperty(name, out var v)) return null;
        return v.ValueKind switch
        {
            JsonValueKind.String => v.GetString(),
            JsonValueKind.Number => v.GetRawText(),
            JsonValueKind.True => "1",
            JsonValueKind.False => "0",
            _ => null,
        };
    }

    private static string Preview(string value) =>
        value.Length <= 12 ? value : value[..8] + "…" + value[^4..];

    private static string Snippet(string text)
    {
        var one = Regex.Replace(text, @"\s+", " ").Trim();
        return one.Length <= 160 ? one : one[..160] + "…";
    }

    public void Dispose()
    {
        _follow.Dispose();
        _noRedirect.Dispose();
    }
}
