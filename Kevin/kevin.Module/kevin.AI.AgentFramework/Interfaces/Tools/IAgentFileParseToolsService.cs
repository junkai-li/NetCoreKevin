using System.ComponentModel;
using System.ComponentModel.DataAnnotations;

namespace kevin.AI.AgentFramework.Interfaces.Tools
{
    /// <summary>
    /// 给智能体调用的远程文件工具：解析文档为纯文本，或按原样分段读取原始内容。
    /// 解析复用与上传附件/知识库相同的解析管线（PDF/Word/Excel/PPT/HTML/Markdown/文本）。
    /// 返回解析后的文本内容，发生错误时以 "❌ " 开头。
    /// </summary>
    public interface IAgentFileParseToolsService
    {
        [Description("解析远程文件。参数：url, fileName, cancellationToken。")]
        Task<string> ParseRemoteFileAsync(
            [Description("要解析的远程文件完整 URL 不能为 null")][Required] string url,
            [Description("文件名（含扩展名，如 xx.pdf），不传时从 URL 提取；扩展名决定解析方式")] string? fileName = null,
            [Description("用于取消请求的 CancellationToken")] CancellationToken cancellationToken = default);

        [Description("原样读取远程文件。参数：url, fileName, offset, maxBytes, cancellationToken。")]
        Task<string> ReadRemoteFileAsync(
            [Description("要读取的远程文件完整 URL 不能为 null")][Required] string url,
            [Description("文件名（含扩展名，如 xx.csv），不传时从 URL 提取；用于判定按文本还是 base64 返回")] string? fileName = null,
            [Description("起始字节偏移，从 0 开始；后续按上次返回的 nextOffset 继续，默认 0")] long offset = 0,
            [Description("本次最多读取的字节数，传 0 或超限时按内容长度限制自动推算")] int maxBytes = 0,
            [Description("用于取消请求的 CancellationToken")] CancellationToken cancellationToken = default);
    }
}
