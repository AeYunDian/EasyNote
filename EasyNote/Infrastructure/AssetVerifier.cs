using System.IO;
using System.Security.Cryptography;
namespace EasyNote.Infrastructure;

/// <summary>
/// 资源完整性校验。
/// 顶部手动维护清单：定义了哪些就校验哪些，未定义的一律视为可用。
/// </summary>
public static class AssetVerifier
{
    // ============================================================
    //  配置区：手动维护。每新增一个需要校验的文件，加一行。
    //
    //  Sha256 获取方式（二选一）：
    //    PowerShell:  Get-FileHash -Algorithm SHA256 -Path .\file.wav
    //    CMD:         certutil -hashfile file.wav SHA256
    //  输出为 64 位十六进制，转小写后填入。
    //
    //  IsCritical = true  ：校验失败 → 拒绝启动
    //  IsCritical = false ：校验失败 → 启动，但禁用该资源并提示用户
    // ============================================================
    private static readonly AssetEntry[] Entries =
    {
        new(
            RelativePath: @"Assets\Audio\TimerWarning.wav",
            Sha256:       "a8285d6a66d66f6f5cc6cfcaebf843f185b1317ba745db2402fc5b8125a046fe",
            IsCritical:   false,
            Description:  "计时警告音"),

        new(
            RelativePath: @"Assets\Audio\TimerEnding.wav",
            Sha256:       "f7c7440e1bfb1c7349f3aaaac8d520aff9c610b09aacde4247f87a8afa4e8290",
            IsCritical:   false,
            Description:  "计时结束音"),

#if DEBUG
                new(
            RelativePath: $"{System.Reflection.Assembly.GetExecutingAssembly().GetName().Name}.pdb",
            Sha256:       "",
            IsCritical:   false,
            Description:  "调试信息"),
#endif

        // 示例：未来若加入品牌字体，且缺失会导致界面严重错乱
        // new(
        //     RelativePath: @"Assets\Fonts\Brand.ttf",
        //     Sha256:       "……",
        //     IsCritical:   true,
        //     Description:  "品牌字体"),
        // 示例：只要求文件存在，不校验内容
        // new(
        //     RelativePath: @"Assets\Audio\custom.wav",
        //     Sha256:       "",
        //     IsCritical:   false,
        //     Description:  "用户可替换的提示音"),
    };

    // ============================================================
    //  数据结构
    // ============================================================

    private sealed record AssetEntry(
        string RelativePath,
        string Sha256,
        bool IsCritical,
        string Description);

    public sealed record AssetFailure(
        string RelativePath,
        string Description,
        bool IsCritical,
        string Reason);

    public sealed class VerifyResult
    {
        public List<AssetFailure> Failures { get; } = new();

        public bool HasCriticalFailure => Failures.Any(f => f.IsCritical);
        public bool HasNonCriticalFailure => Failures.Any(f => !f.IsCritical);
        public bool Ok => Failures.Count == 0;
    }

    // ============================================================
    //  校验与查询
    // ============================================================

    private static readonly object Gate = new();

    private static readonly HashSet<string> Failed =
        new(StringComparer.OrdinalIgnoreCase);

    private static readonly HashSet<string> Critical =
        new(StringComparer.OrdinalIgnoreCase);

    private static VerifyResult? _last;
    private static bool _verified;

    /// <summary>
    /// 执行校验。幂等：重复调用返回同一结果。可在后台线程调用。
    /// </summary>
    public static VerifyResult Verify()
    {
        lock (Gate)
        {
            if (_verified) return _last!;

            var result = new VerifyResult();

            foreach (var entry in Entries)
            {
                var key = Normalize(entry.RelativePath);

                if (entry.IsCritical)
                {
                    Critical.Add(key);
                }

                var full = Path.Combine(AppContext.BaseDirectory, key);

                if (!File.Exists(full))
                {
                    Failed.Add(key);
                    result.Failures.Add(new AssetFailure(
                        entry.RelativePath, entry.Description,
                        entry.IsCritical, "文件缺失"));
                    continue;
                }
                if (string.IsNullOrWhiteSpace(entry.Sha256))
                {
                    continue;
                }
                string actual;
                try
                {
                    using var fs = File.OpenRead(full);
                    actual = Convert.ToHexString(SHA256.HashData(fs)).ToLowerInvariant();
                }
                catch (Exception ex)
                {
                    Failed.Add(key);
                    result.Failures.Add(new AssetFailure(
                        entry.RelativePath, entry.Description,
                        entry.IsCritical, "读取失败：" + ex.Message));
                    continue;
                }

                if (!string.Equals(actual, entry.Sha256, StringComparison.OrdinalIgnoreCase))
                {
                    Failed.Add(key);
                    result.Failures.Add(new AssetFailure(
                        entry.RelativePath, entry.Description,
                        entry.IsCritical, "哈希不符"));
                }
            }

            _last = result;
            _verified = true;

            if (result.Failures.Count > 0)
            {
                WriteLog(result);
            }

            return result;
        }
    }

    /// <summary>
    /// 指定资源是否可用。
    /// - 未在清单中登记：返回 true（不校验则视为可用）
    /// - 已登记且通过：返回 true
    /// - 已登记但失败：返回 false
    /// </summary>
    public static bool IsAvailable(string relativePath)
    {
        EnsureVerified();
        return !Failed.Contains(Normalize(relativePath));
    }

    /// <summary>指定资源是否为敏感文件。</summary>
    public static bool IsCritical(string relativePath)
    {
        EnsureVerified();
        return Critical.Contains(Normalize(relativePath));
    }

    private static void EnsureVerified()
    {
        if (!_verified) Verify();
    }

    private static string Normalize(string path)
        => path.Replace('/', '\\').TrimStart('\\');

    private static void WriteLog(VerifyResult result)
    {
        try
        {
            var dir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "EasyNote");
            Directory.CreateDirectory(dir);

            var body = string.Join(Environment.NewLine,
                result.Failures.Select(f =>
                    $"  - {f.RelativePath} [{f.Description}] " +
                    $"{(f.IsCritical ? "敏感" : "非敏感")}：{f.Reason}"));

            File.AppendAllText(
                Path.Combine(dir, "integrity.log"),
                $"[{DateTime.Now:u}] 资源校验失败{Environment.NewLine}{body}{Environment.NewLine}{Environment.NewLine}");
        }
        catch
        {
            // 日志失败忽略
        }
    }
}