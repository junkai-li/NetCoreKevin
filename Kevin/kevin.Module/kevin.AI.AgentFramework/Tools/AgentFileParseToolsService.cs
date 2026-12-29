using kevin.AI.AgentFramework.Dto;
using kevin.AI.AgentFramework.Interfaces;
using kevin.AI.AgentFramework.Interfaces.Tools;
using kevin.AI.AgentFramework.Modality;
using kevin.AI.AgentFramework.TextLimits;
using kevin.Domain.Share.Enums;
using Kevin.Common.Helper.FileHandleTools;
using Microsoft.Extensions.AI;
using OpenAI;
using System.ClientModel;
using System.ComponentModel;
using System.Text;

namespace kevin.AI.AgentFramework.Tools
{
    /// <summary>
    /// 给智能体调用的远程文件工具：下载 URL 指向的文档并解析为纯文本（ParseRemoteFileAsync）；
    /// 或按字节区间原样读取远程文件内容（ReadRemoteFileAsync，文本原样/base64 分片 + 续读偏移）。
    /// 解析管线与上传附件/知识库共用 <see cref="IModalityContentBuilder"/>，支持 PDF/Word/Excel/PPT/HTML/Markdown/文本/图片/音频。
    /// 返回解析后的文本内容，发生错误时以 "❌ " 开头。
    /// </summary>
    public class AgentFileParseToolsService : IAgentFileParseToolsService
    {
        private readonly IAIShareInfoService _aIShareInfoService;
        private readonly IModalityContentBuilder _modalityContentBuilder;

        /// <summary>图片解析提示词：文字逐字转录/表格图表结构数据/主体场景描述</summary>
        private const string ImageParsePrompt =
            "你是一个图片内容解析助手。请详细描述这张图片的内容：若包含文字请逐字转录；" +
            "若有表格或图表，请说明其结构与关键数据；并概述主体、场景与重要细节。只输出描述文本。";

        /// <summary>音频解析提示词：完整转录语音、保留关键信息、音乐环境音简要说明</summary>
        private const string AudioParsePrompt =
            "你是一个音频内容解析助手。请完整、准确地转录这段音频中的语音内容，" +
            "保留语义与关键信息（人名、数字、结论等）；若包含音乐或环境音请简要说明。只输出转录文本。";

        /// <summary>文档页面图解析提示词：逐页完整转录页面渲染图内容，补齐扫描件/转曲文档的文字层缺口</summary>
        private const string DocumentImagesParsePrompt =
            "你是一个文档页面内容解析助手。以下是同一份文档的若干页面渲染图。请逐页完整转录页面内容：" +
            "正文文字逐字转录；表格还原为 Markdown 表格；图表说明其结构与关键数据。只输出转录与描述文本。";

        /// <summary>分片读取的最小字节数：字符预算配得极小时也保证单次能取到数据，避免 offset 停滞</summary>
        private const int MinSegmentBytes = 256;

        /// <summary>分片结果头部元信息预留的字符数（不占用正文额度）</summary>
        private const int SegmentHeaderReserveChars = 512;

        public AgentFileParseToolsService(
            IAIShareInfoService aIShareInfoService,
            IModalityContentBuilder modalityContentBuilder)
        {
            _aIShareInfoService = aIShareInfoService;
            _modalityContentBuilder = modalityContentBuilder;
        }

        [Description("解析远程文件。下载指定 URL 的文件并解析内容，支持 PDF、Word、Excel、PPT、HTML、Markdown、文本等文档类型；图片会调用视觉模型解析为文字描述，音频会调用音频理解模型转录为文字；扫描件/转曲类 PDF 等文档会结合页面渲染图调用当前会话模型逐页转录；当用户提供文件/媒体链接并需要读取、总结、分析其内容时调用。")]
        public async Task<string> ParseRemoteFileAsync(
            [Description("要解析的远程文件完整 URL 不能为 null")] string url,
            [Description("文件名（含扩展名，如 xx.pdf），不传时从 URL 提取；扩展名决定解析方式")] string? fileName = null,
            [Description("用于取消请求的 CancellationToken")] CancellationToken cancellationToken = default)
        {
            try
            {
                // 域名护栏与 HTTP 工具一致：URL 必须落在智能体授权域名名单内
                if (!CommandGuardrails.IsUrlAuthorized(url, _aIShareInfoService.GetData().AuthorizedDomainsList))
                    return CommandGuardrails.UnauthorizedDomainMessage(url);

                var result = await _modalityContentBuilder.BuildAsync(url, fileName, cancellationToken);

                if (!string.IsNullOrEmpty(result.Error))
                    return $"❌ 解析失败: {result.Error}";

                // 图片/音频走媒体通道：调用多模态模型解析为文字描述/转录后返回
                if (result.Kind == ModalityKind.Image || result.Kind == ModalityKind.Audio)
                    return await ParseMediaWithModelAsync(result, cancellationToken);

                // 文档分支：文本提取 + 页面渲染图经当前会话模型逐页转录（扫描件/转曲文档的文字层缺口补齐）
                return await ParseDocumentWithImagesAsync(result, cancellationToken);
            }
            catch (OperationCanceledException)
            {
                throw; // 取消向上传播，让主流程走 CancellationToken 中止路径
            }
            catch (Exception ex)
            {
                return $"❌ 解析失败: {ex.Message}";
            }
        }

        [Description("原样读取远程文件内容（不做解析/提取）。文本类按原文返回，二进制类按 base64 返回；单次只返回一段，头部给出文件总字节、本次区间、是否读完与 nextOffset，数据量超过单次上限时按 offset 分段继续读取。当需要文件的原始内容（而非解析后的文本）、或需要按字节范围逐步读取大文件时调用。")]
        public async Task<string> ReadRemoteFileAsync(
            [Description("要读取的远程文件完整 URL 不能为 null")] string url,
            [Description("文件名（含扩展名，如 xx.csv），不传时从 URL 提取；用于判定按文本还是 base64 返回")] string? fileName = null,
            [Description("起始字节偏移，从 0 开始；后续按上次返回的 nextOffset 继续")] long offset = 0,
            [Description("本次最多读取的字节数，传 0 或超限时按内容长度限制自动推算")] int maxBytes = 0,
            [Description("用于取消请求的 CancellationToken")] CancellationToken cancellationToken = default)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(url))
                    return "❌ 读取失败: 文件 URL 不能为空。";

                // 域名护栏与解析工具一致：远程文件只能读智能体授权域名下的地址
                var share = _aIShareInfoService.GetData();
                if (!CommandGuardrails.IsUrlAuthorized(url, share?.AuthorizedDomainsList))
                    return CommandGuardrails.UnauthorizedDomainMessage(url);

                if (offset < 0) offset = 0;

                var name = ResolveFileName(url, fileName);
                var segmentBytes = ResolveSegmentBytes(maxBytes, share?.ContentLengthLimit ?? 0);

                var segment = await RemoteFileRangeReader.ReadAsync(url, offset, segmentBytes, cancellationToken);
                if (segment.Bytes.Length == 0)
                    return EmptySegmentMessage(offset, segment.TotalLength);

                var isText = IsTextContent(segment.MimeType, name);
                var encoding = ResolveTextEncoding(segment.Charset);
                int consumedBytes;
                string body;
                if (isText)
                {
                    // 文本：末尾被区间切断的多字节字符留给下一段，避免接缝处出现替换字符
                    consumedBytes = IsUtf8(encoding) ? RemoteFileRangeReader.GetSafeUtf8Length(segment.Bytes) : segment.Bytes.Length;
                    if (consumedBytes <= 0) consumedBytes = segment.Bytes.Length;
                    body = encoding.GetString(segment.Bytes, 0, consumedBytes);
                }
                else
                {
                    consumedBytes = segment.Bytes.Length;
                    body = Convert.ToBase64String(segment.Bytes);
                }

                return BuildSegmentResult(name, segment, body, consumedBytes, segment.Start + consumedBytes, segmentBytes, isText, encoding);
            }
            catch (OperationCanceledException)
            {
                throw; // 取消向上传播，走 CancellationToken 中止路径
            }
            catch (Exception ex)
            {
                return $"❌ 读取失败: {ex.Message}";
            }
        }

        /// <summary>
        /// 分片结果组装：头部给出文件总字节、本次区间、是否读完与下次 offset，正文前后用标记包裹，
        /// 让模型能分清"元信息"与"文件原文"。续读提示只在确实还有后续字节时给出。
        /// </summary>
        private static string BuildSegmentResult(
            string fileName,
            RemoteFileRange segment,
            string body,
            int consumedBytes,
            long nextOffset,
            int requestedBytes,
            bool isText,
            Encoding encoding)
        {
            // 总长度已知就以总长度判断；未知（服务器未返回 Content-Range）时，取满一个分片即认为还有后续
            var hasMore = segment.TotalLength > 0
                ? nextOffset < segment.TotalLength
                : segment.Bytes.Length >= requestedBytes;

            var header = new StringBuilder();
            header.AppendLine("【远程文件原样分片】");
            header.AppendLine($"- 文件：{fileName}");
            header.AppendLine(isText
                ? $"- 内容类型：{segment.MimeType}（按文本原样返回，字符集 {encoding.WebName}）"
                : $"- 内容类型：{segment.MimeType}（二进制，正文为 base64）");
            header.AppendLine(segment.TotalLength > 0
                ? $"- 文件总字节：{segment.TotalLength}"
                : "- 文件总字节：未知（服务器未返回长度）");
            header.AppendLine($"- 本次区间：offset={segment.Start}，读取 {segment.Bytes.Length} 字节，已消费 {consumedBytes} 字节");
            if (hasMore)
            {
                header.AppendLine(segment.TotalLength > 0
                    ? $"- 是否读完：否，剩余 {segment.TotalLength - nextOffset} 字节"
                    : "- 是否读完：否");
                header.AppendLine($"- 继续读取：ReadRemoteFileAsync(offset={nextOffset})");
            }
            else
            {
                header.AppendLine("- 是否读完：是（已到文件末尾）");
            }
            header.AppendLine("【分片内容开始】");
            return header.ToString() + body + "\n【分片内容结束】";
        }

        /// <summary>
        /// 分片字节数换算：ContentLengthLimit 是字符额度，文本按 1 字节≈1 字符、base64 按 3 字节→4 字符的
        /// 最坏情况取保守口径，保证单段渲染结果连同头部元信息都不会二次超限（否则落库再截断，offset 就接不上）。
        /// </summary>
        private static int ResolveSegmentBytes(int requestedBytes, int charBudget)
        {
            if (charBudget <= 0)
            {
                var requested = requestedBytes > 0 ? requestedBytes : RemoteFileRangeReader.MaxRangeBytes;
                return Math.Clamp(requested, MinSegmentBytes, RemoteFileRangeReader.MaxRangeBytes);
            }

            var contentBudget = Math.Max(charBudget - SegmentHeaderReserveChars, MinSegmentBytes);
            var autoBytes = Math.Max(contentBudget * 3 / 4, MinSegmentBytes);
            var limit = requestedBytes > 0 ? Math.Min(requestedBytes, autoBytes) : autoBytes;
            return Math.Clamp(limit, MinSegmentBytes, RemoteFileRangeReader.MaxRangeBytes);
        }

        /// <summary>空分片兜底：区分空文件、已越过末尾、服务器未返回数据三种情况</summary>
        private static string EmptySegmentMessage(long offset, long totalLength)
        {
            if (totalLength == 0)
                return "❌ 读取失败: 文件内容为空（0 字节）。";
            if (totalLength > 0 && offset >= totalLength)
                return $"❌ 读取失败: offset={offset} 已到文件末尾（文件总字节 {totalLength}），无需继续读取。";
            return $"❌ 读取失败: offset={offset} 处未读取到内容（服务器未返回数据）。";
        }

        /// <summary>常见文本扩展名：服务器 Content-Type 不可靠（octet-stream）时的兜底判定</summary>
        private static readonly string[] TextExtensions =
            [".txt", ".csv", ".json", ".xml", ".log", ".md", ".markdown", ".html", ".htm", ".yml", ".yaml", ".ini", ".sql", ".css", ".js", ".ts", ".py", ".cs"];

        /// <summary>
        /// 是否按文本返回：优先信 HTTP Content-Type（text/* 与 json/xml/yaml/csv 等结构化文本），
        /// 缺失或为 octet-stream 时按扩展名兜底，仍未识别的按二进制走 base64（更保守，不会把二进制解成乱码）。
        /// </summary>
        private static bool IsTextContent(string? mime, string fileName)
        {
            if (!string.IsNullOrWhiteSpace(mime)
                && !string.Equals(mime, "application/octet-stream", StringComparison.OrdinalIgnoreCase))
            {
                if (mime.StartsWith("text/", StringComparison.OrdinalIgnoreCase))
                    return true;
                return mime.Contains("json", StringComparison.OrdinalIgnoreCase)
                    || mime.Contains("xml", StringComparison.OrdinalIgnoreCase)
                    || mime.Contains("yaml", StringComparison.OrdinalIgnoreCase)
                    || mime.Contains("csv", StringComparison.OrdinalIgnoreCase)
                    || mime.Contains("javascript", StringComparison.OrdinalIgnoreCase)
                    || mime.Contains("x-www-form-urlencoded", StringComparison.OrdinalIgnoreCase);
            }

            var extension = Path.GetExtension(fileName).ToLowerInvariant();
            return TextExtensions.Contains(extension);
        }

        /// <summary>字符集解析：声明的字符集不可用时回落到 UTF-8</summary>
        private static Encoding ResolveTextEncoding(string? charset)
        {
            if (!string.IsNullOrWhiteSpace(charset))
            {
                try
                {
                    return Encoding.GetEncoding(charset.Trim('"', ' '));
                }
                catch (ArgumentException)
                {
                    // 未注册/非法字符集：回落 UTF-8
                }
            }
            return Encoding.UTF8;
        }

        /// <summary>是否 UTF-8：只有 UTF-8 需要做多字节字符边界裁剪</summary>
        private static bool IsUtf8(Encoding encoding) => encoding.CodePage == Encoding.UTF8.CodePage;

        /// <summary>文件名兜底：入参优先，其次从 URL 提取，失败时用占位名</summary>
        private static string ResolveFileName(string url, string? fileName)
        {
            if (!string.IsNullOrWhiteSpace(fileName))
                return fileName!;
            try
            {
                var name = Path.GetFileName(new Uri(url).LocalPath);
                return string.IsNullOrWhiteSpace(name) ? "file" : name;
            }
            catch
            {
                return "file";
            }
        }

        /// <summary>
        /// 图片/音频媒体模型化解析：复用当前会话智能体的同一模型（连接信息来自会话共享上下文 AIShareInfoDto，
        /// 由对话链路 InitData 注入）→ prompt + 媒体 DataContent 调模型 → 返回文字描述。
        /// 无会话模型上下文/不支持/失败/空描述全部映射为 ❌ 友好文本返回，不抛异常不中断对话；仅取消（OperationCanceledException）向上传播。
        /// </summary>
        private async Task<string> ParseMediaWithModelAsync(ModalityContentResult result, CancellationToken cancellationToken)
        {
            var isImage = result.Kind == ModalityKind.Image;
            var capabilityName = isImage ? "图片视觉" : "音频理解";
            var mediaName = isImage ? "图片" : "音频";

            // 1. 取当前会话智能体模型连接（对话/预热链路 InitData 注入）：缺失说明工具运行在无会话上下文的环境
            var share = _aIShareInfoService.GetData();
            if (share == null || string.IsNullOrWhiteSpace(share.AIUrl) || string.IsNullOrWhiteSpace(share.AIDefaultModel))
                return $"❌ 解析失败: 当前会话无智能体模型上下文，无法解析{mediaName}内容。";

            // 2. 音频能力门禁：当前会话模型须具备 AudioUnderstanding 能力位
            if (!isImage && !share.EnableAudioInput)
                return $"❌ 解析失败: 当前会话模型不支持音频理解能力，无法解析音频内容。";

            // 3. 媒体二进制载体缺失（理论上 BuildAsync 成功时必为 DataContent）：按空描述兜底
            if (result.Content is not DataContent data)
                return $"❌ 解析失败: 未能从{mediaName}中解析出内容描述。";

            // 4. 复用会话模型构造 IChatClient 并调用（模型调用段独立 try/catch，错误全量转友好文本）
            try
            {
                var chatClient = BuildSessionChatClient(share);

                var message = new ChatMessage(ChatRole.User, new List<AIContent>
                {
                    new TextContent(isImage ? ImageParsePrompt : AudioParsePrompt),
                    data
                });
                var response = await chatClient.GetResponseAsync(new ChatMessage[] { message }, cancellationToken: cancellationToken);
                var text = response.Text;

                if (string.IsNullOrWhiteSpace(text))
                    return $"❌ 解析失败: 未能从{mediaName}中解析出内容描述。";

                return CharLimits.TruncateToolResult(text, share.ContentLengthLimit);
            }
            catch (OperationCanceledException)
            {
                throw; // 用户取消向上传播，不打断取消语义
            }
            catch (ClientResultException cre) when ((int)cre.Status == 400)
            {
                // 400/参数不支持类异常：模型大概率不具备该模态理解能力
                return $"❌ 解析失败: 当前会话模型可能不支持{capabilityName}能力，请检查模型能力配置。";
            }
            catch (Exception ex)
            {
                return $"❌ 解析失败: 模型解析{mediaName}内容失败: {ex.Message}";
            }
        }

        /// <summary>
        /// 文档分支解析：Builder 已返回提取文本（文字层）与页面渲染图（result.Images，PDF 整页渲染、word/excel 内嵌图等）。
        /// 有渲染图且存在会话模型上下文时，把全部页面图（数量/体积已受 ModalityOptions 三重守卫约束）一次多模态请求
        /// 交给当前会话智能体模型逐页转录，与文本合并返回——补齐扫描件/转曲 PDF「文字层为空、信息只在渲染图里」的缺口。
        /// 无会话上下文（后台任务等）或无渲染图时退化为纯文本返回，不阻断既有文档解析。
        /// </summary>
        private async Task<string> ParseDocumentWithImagesAsync(ModalityContentResult result, CancellationToken cancellationToken)
        {
            var text = result.ExtractedText ?? string.Empty;

            // 无会话模型上下文 或 无页面渲染图：退化为纯文本路径（空文本仍返回友好错误，与既有行为一致）
            var share = _aIShareInfoService.GetData();
            if (share == null
                || string.IsNullOrWhiteSpace(share.AIUrl)
                || string.IsNullOrWhiteSpace(share.AIDefaultModel)
                || result.Images is not { Count: > 0 } images)
            {
                return DocumentTextFallback(text);
            }

            try
            {
                var chatClient = BuildSessionChatClient(share);
                var contents = new List<AIContent> { new TextContent(DocumentImagesParsePrompt) };
                contents.AddRange(images);

                var response = await chatClient.GetResponseAsync(
                    new ChatMessage[] { new ChatMessage(ChatRole.User, contents) },
                    cancellationToken: cancellationToken);

                if (string.IsNullOrWhiteSpace(response.Text))
                    return AppendDocumentImageNote(text, "文档页面图片未能解析出内容描述");

                return MergeDocumentTextAndImages(text, response.Text);
            }
            catch (OperationCanceledException)
            {
                throw; // 用户取消向上传播，不打断取消语义
            }
            catch (ClientResultException cre) when ((int)cre.Status == 400)
            {
                // 400/参数不支持类异常：模型大概率不具备图片视觉能力——文本可用则降级带注返回
                return AppendDocumentImageNote(text, $"当前会话模型可能不支持图片视觉能力（HTTP {(int)cre.Status}）");
            }
            catch (Exception ex)
            {
                // 其余异常：图片增强失败不掩盖文本结果，文本为空才升级为错误
                return AppendDocumentImageNote(text, $"文档页面图片解析失败: {ex.Message}");
            }
        }

        /// <summary>纯文本兜底：文本非空按工具返回口径截断；为空返回与既有行为一致的友好错误</summary>
        private string DocumentTextFallback(string text)
            => string.IsNullOrEmpty(text)
                ? "❌ 解析失败: 未能从文件中提取到文本内容。"
                : CharLimits.TruncateToolResult(text, _aIShareInfoService.GetData()?.ContentLengthLimit ?? 0);

        /// <summary>文本与页面图解析结果合并：空文本（扫描件）直接用转录；有文本则拼接分节标记后统一截断</summary>
        private string MergeDocumentTextAndImages(string text, string imageDescription)
        {
            var merged = string.IsNullOrEmpty(text)
                ? imageDescription
                : text + "\n\n【文档页面图片内容解析】\n" + imageDescription;
            return CharLimits.TruncateToolResult(merged, _aIShareInfoService.GetData()?.ContentLengthLimit ?? 0);
        }

        /// <summary>图片增强失败但文本可用：文本追加一条失败注记返回；文本为空则升级为友好错误</summary>
        private static string AppendDocumentImageNote(string text, string note)
            => string.IsNullOrEmpty(text)
                ? $"❌ 解析失败: 文档文本提取为空，且页面图片解析未成功（{note}）。"
                : text + $"\n\n(文档页面图片解析未成功: {note})";

        /// <summary>复用当前会话智能体模型构造 IChatClient（连接信息来自会话共享上下文）</summary>
        private static Microsoft.Extensions.AI.IChatClient BuildSessionChatClient(AIShareInfoDto share)
            => new OpenAIClient(
                new ApiKeyCredential(string.IsNullOrWhiteSpace(share.AIKeySecret) ? "local" : share.AIKeySecret),
                new OpenAIClientOptions { Endpoint = new Uri(share.AIUrl) })
                .GetChatClient(share.AIDefaultModel).AsIChatClient();
    }
}
