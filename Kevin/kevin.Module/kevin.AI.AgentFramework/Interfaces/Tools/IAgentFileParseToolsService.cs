using System.ComponentModel;
using System.ComponentModel.DataAnnotations;

namespace kevin.AI.AgentFramework.Interfaces.Tools
{
    /// <summary>
    /// 给智能体调用的远程文件工具：解析文档为纯文本，或按原样分段读取文本文件内容。
    /// 解析复用与上传附件/知识库相同的解析管线（PDF/Word/Excel/PPT/HTML/Markdown/文本）。
    /// 返回解析后的文本内容，发生错误时以 "❌ " 开头。
    /// </summary>
    public interface IAgentFileParseToolsService
    {
        [Description("解析远程文件。参数：url, fileName, offset, cancellationToken。")]
        Task<string> ParseRemoteFileAsync(
            [Description("远程文件完整 URL")][Required] string url,
            [Description("文件名（含扩展名，如 xx.pdf），不传时从 URL 提取；扩展名决定解析方式")] string? fileName = null,
            [Description("解析文本的起始字符偏移，默认 0；续读时传上次返回的 nextOffset")] int offset = 0,
            [Description("取消请求的 CancellationToken")] CancellationToken cancellationToken = default);

        [Description("读取远程文件。参数：url, fileName, offset, maxBytes, cancellationToken。")]
        Task<string> ReadRemoteFileAsync(
            [Description("远程文件完整 URL")][Required] string url,
            [Description("文件名（含扩展名，如 xx.csv / xx.docx），不传时从 URL 提取；用于判定文本还是二进制")] string? fileName = null,
            [Description("起始字节偏移，默认 0；续读时传上次返回的 nextOffset（仅文本文件分段生效）")] long offset = 0,
            [Description("本次最多读取字节数，传 0 或超限时按内容长度限制自动推算")] int maxBytes = 0,
            [Description("取消请求的 CancellationToken")] CancellationToken cancellationToken = default);
    }
}
