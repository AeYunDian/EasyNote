namespace EasyNote.Features.Storage;

/// <summary>
/// 文稿元数据。只承载业务字段；
/// 应用版本号在写入时从程序集读取，不落模型（读取端也刻意忽略）。
/// </summary>
public sealed class DocumentMetadata
{
    public string Title { get; set; } = "未命名";
    public string Description { get; set; } = "";
    public string Author { get; set; } = Environment.UserName;
    public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;
    public DateTime ModifiedUtc { get; set; } = DateTime.UtcNow;
    public double CanvasWidth { get; set; } = 1920;
    public double CanvasHeight { get; set; } = 1080;
}