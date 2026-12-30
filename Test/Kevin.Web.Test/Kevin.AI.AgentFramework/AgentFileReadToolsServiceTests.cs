using System.Net;
using System.Net.Http.Headers;
using System.Reflection;
using System.Text;
using kevin.AI.AgentFramework.Dto;
using kevin.AI.AgentFramework.Interfaces;
using kevin.AI.AgentFramework.Interfaces.Tools;
using kevin.AI.AgentFramework.Modality;
using kevin.AI.AgentFramework.Tools;
using kevin.Domain.Share.Enums;
using Kevin.Common.Helper.FileHandleTools;

namespace Kevin.Unit.Test.Kevin.AI.AgentFramework
{
    /// <summary>
    /// ReadRemoteFileAsync（远程文件原样分段读取）测试：
    /// 覆盖 Range 206 / 服务器忽略 Range 的 200 兜底 / 416 越界、请求区间收敛、UTF-8 多字节字符边界裁剪，
    /// 以及工具侧的域名护栏与空 URL 兜底。依赖均用手写 fake，不引入 mock 框架。
    /// </summary>
    public class AgentFileReadToolsServiceTests
    {
        private const string AuthorizedUrl = "https://files.example.com/data.csv";
        private const string UnauthorizedUrl = "https://evil.example.org/data.csv";

        /// <summary>共享信息 fake：授权域名白名单只放行 files.example.com，ContentLengthLimit 可按用例设定</summary>
        private sealed class FakeShareInfoService : IAIShareInfoService
        {
            private readonly AIShareInfoDto _data = new AIShareInfoDto
            {
                AuthorizedDomainsList = new List<string> { "files.example.com" },
            };

            public FakeShareInfoService(int contentLengthLimit) => _data.ContentLengthLimit = contentLengthLimit;

            public AIShareInfoDto GetData() => _data;

            public void InitData(AIShareInfoDto data) { }
        }

        /// <summary>内容构造器 fake：本类不触达解析分支，返回空文档结果即可</summary>
        private sealed class FakeContentBuilder : IModalityContentBuilder
        {
            public Task<ModalityContentResult> BuildAsync(string fileUrl, string? fileName, CancellationToken cancellationToken = default)
                => Task.FromResult(new ModalityContentResult(ModalityKind.Document, fileName ?? "", null, null, null));
        }

        private static AgentFileParseToolsService CreateService(int contentLengthLimit = 0)
            => new AgentFileParseToolsService(new FakeShareInfoService(contentLengthLimit), new FakeContentBuilder());

        /// <summary>按请求返回预设响应的传输层 fake，并把请求头记录下来供断言</summary>
        private sealed class StubHandler : HttpMessageHandler
        {
            private readonly Func<HttpRequestMessage, HttpResponseMessage> _factory;
            public List<HttpRequestMessage> Requests { get; } = new();

            public StubHandler(Func<HttpRequestMessage, HttpResponseMessage> factory) => _factory = factory;

            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                Requests.Add(request);
                return Task.FromResult(_factory(request));
            }
        }

        private static HttpClient CreateClient(StubHandler handler) => new HttpClient(handler);

        private static HttpResponseMessage BuildPartial(byte[] payload, long from, long to, long total)
        {
            var response = new HttpResponseMessage(HttpStatusCode.PartialContent)
            {
                Content = new ByteArrayContent(payload)
            };
            response.Content.Headers.ContentType = new MediaTypeHeaderValue("text/plain");
            response.Content.Headers.ContentRange = new ContentRangeHeaderValue(from, to, total);
            return response;
        }

        [Fact]
        public async Task Reader_RangeReturned206_ReportsSegmentAndTotalLength()
        {
            var payload = Encoding.UTF8.GetBytes("56789");
            var handler = new StubHandler(_ => BuildPartial(payload, 5, 9, 20));

            var actual = await RemoteFileRangeReader.ReadAsync(AuthorizedUrl, 5, 5, CreateClient(handler));

            Assert.Equal(payload, actual.Bytes);
            Assert.Equal(5L, actual.Start);
            Assert.Equal(20L, actual.TotalLength);
            Assert.True(actual.RangeSupported);
            // 即使从 0 开始也要带 Range 头，否则拿不到文件总长度
            Assert.Equal(new RangeHeaderValue(5, 9).ToString(), handler.Requests[0].Headers.Range!.ToString());
        }

        [Fact]
        public async Task Reader_ServerIgnoresRange_ReturnsSameSegmentViaLocalSkip()
        {
            var full = Encoding.UTF8.GetBytes("0123456789ABCDEFGHIJ");
            var handler = new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new ByteArrayContent(full)
            });

            var actual = await RemoteFileRangeReader.ReadAsync(AuthorizedUrl, 10, 5, CreateClient(handler));

            Assert.Equal(Encoding.UTF8.GetBytes("ABCDE"), actual.Bytes);
            Assert.Equal(10L, actual.Start);
            Assert.Equal(20L, actual.TotalLength);
            Assert.False(actual.RangeSupported);
        }

        [Fact]
        public async Task Reader_StartBeyondEnd_ReturnsEmptyWithTotalLength()
        {
            var handler = new StubHandler(_ =>
            {
                var response = new HttpResponseMessage(HttpStatusCode.RequestedRangeNotSatisfiable)
                {
                    Content = new ByteArrayContent(Array.Empty<byte>())
                };
                response.Content.Headers.ContentRange = new ContentRangeHeaderValue(20);
                return response;
            });

            var actual = await RemoteFileRangeReader.ReadAsync(AuthorizedUrl, 20, 10, CreateClient(handler));

            Assert.Empty(actual.Bytes);
            Assert.Equal(20L, actual.TotalLength);
        }

        [Fact]
        public async Task Reader_OversizeRequest_ClampedToMaxRangeBytes()
        {
            var payload = new byte[16];
            var handler = new StubHandler(_ => BuildPartial(payload, 0, 15, 16));

            await RemoteFileRangeReader.ReadAsync(AuthorizedUrl, 0, int.MaxValue, CreateClient(handler));

            var range = handler.Requests[0].Headers.Range!.Ranges.First();
            Assert.Equal(0L, range.From);
            Assert.Equal((long)RemoteFileRangeReader.MaxRangeBytes - 1, range.To);
        }

        [Fact]
        public void SafeUtf8Length_CompleteChar_ReturnsAllBytes()
        {
            Assert.Equal(3, RemoteFileRangeReader.GetSafeUtf8Length(Encoding.UTF8.GetBytes("中")));
            Assert.Equal(3, RemoteFileRangeReader.GetSafeUtf8Length(Encoding.UTF8.GetBytes("abc")));
            Assert.Equal(4, RemoteFileRangeReader.GetSafeUtf8Length(Encoding.UTF8.GetBytes("😀")));
        }

        [Fact]
        public void SafeUtf8Length_TruncatedMultiByteChar_TrimsIncompleteTail()
        {
            var bytes = Encoding.UTF8.GetBytes("a中");

            // 末字符被切断（只留 1/2 个续字节）：整体留给下一段
            Assert.Equal(1, RemoteFileRangeReader.GetSafeUtf8Length(bytes.AsSpan(0, 2)));
            Assert.Equal(1, RemoteFileRangeReader.GetSafeUtf8Length(bytes.AsSpan(0, 3)));
            Assert.Equal(4, RemoteFileRangeReader.GetSafeUtf8Length(bytes));
        }

        [Fact]
        public void SafeUtf8Length_EmptyInput_ReturnsZero()
        {
            Assert.Equal(0, RemoteFileRangeReader.GetSafeUtf8Length(ReadOnlySpan<byte>.Empty));
        }

        [Fact]
        public async Task ReadRemoteFile_UnauthorizedDomain_ReturnsGuardrailMessage()
        {
            var service = CreateService();

            var actual = await service.ReadRemoteFileAsync(UnauthorizedUrl, "data.csv");

            Assert.StartsWith("❌ 授权拦截", actual);
            Assert.Equal(CommandGuardrails.UnauthorizedDomainMessage(UnauthorizedUrl), actual);
        }

        [Fact]
        public async Task ReadRemoteFile_EmptyUrl_ReturnsFriendlyError()
        {
            var service = CreateService();

            var actual = await service.ReadRemoteFileAsync(" ", "data.csv");

            Assert.StartsWith("❌ 读取失败", actual);
        }

        #region IsTextContent 文本/二进制判定：Office 等含 xml 字样的二进制 MIME 不得误判为文本

        /// <summary>待测私有纯逻辑方法（static），用反射直调，不触网络</summary>
        private static readonly MethodInfo IsTextContentMethod =
            typeof(AgentFileParseToolsService).GetMethod("IsTextContent", BindingFlags.Static | BindingFlags.NonPublic)
            ?? throw new InvalidOperationException("未找到 IsTextContent 私有方法");

        private static bool IsTextContent(string? mime, string fileName)
            => (bool)IsTextContentMethod.Invoke(null, new object?[] { mime, fileName })!;

        [Theory]
        [InlineData("application/vnd.openxmlformats-officedocument.wordprocessingml.document", "a.docx")]
        [InlineData("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "a.xlsx")]
        [InlineData("application/vnd.openxmlformats-officedocument.presentationml.presentation", "a.pptx")]
        [InlineData("application/msword", "a.doc")]
        [InlineData("application/vnd.ms-excel", "a.xls")]
        [InlineData("application/vnd.ms-powerpoint", "a.ppt")]
        [InlineData("application/pdf", "a.pdf")]
        public void IsTextContent_OfficeBinaryMime_TreatedAsBinary(string mime, string fileName)
        {
            // openxmlformats 含 "xml" 子串，历史实现在这里误判为文本并按 UTF-8 解码成乱码
            Assert.False(IsTextContent(mime, fileName));
        }

        [Theory]
        [InlineData("text/html", "a.html")]
        [InlineData("text/csv; charset=utf-8", "a.csv")]
        [InlineData("application/json", "data.bin")]
        [InlineData("application/ld+json", "data.bin")]
        [InlineData("application/xml", "data.bin")]
        [InlineData("application/xhtml+xml", "data.bin")]
        [InlineData("image/svg+xml", "data.bin")]
        [InlineData("application/yaml", "data.bin")]
        [InlineData("application/javascript", "data.bin")]
        [InlineData("application/x-www-form-urlencoded", "data.bin")]
        public void IsTextContent_TextAndStructuredTextMime_TreatedAsText(string mime, string fileName)
        {
            Assert.True(IsTextContent(mime, fileName));
        }

        [Fact]
        public void IsTextContent_OctetStreamOrMissingMime_FallsBackToExtension()
        {
            Assert.False(IsTextContent("application/octet-stream", "a.docx"));
            Assert.False(IsTextContent(null, "a.xlsx"));
            Assert.True(IsTextContent("application/octet-stream", "a.html"));
            Assert.True(IsTextContent(null, "a.md"));
        }

        [Theory]
        [InlineData("deploy.sh")]
        [InlineData("init.ps1")]
        [InlineData("run.bat")]
        [InlineData("index.php")]
        [InlineData("main.go")]
        [InlineData("Main.java")]
        [InlineData("App.vue")]
        [InlineData("config.toml")]
        [InlineData("app.yaml")]
        [InlineData("data.tsv")]
        public void IsTextContent_ScriptAndConfigExtension_ReturnsRawText(string fileName)
        {
            // 服务器给出 octet-stream 时按扩展名兜底，脚本/配置类文件返回原文而非 base64
            Assert.True(IsTextContent("application/octet-stream", fileName));
        }

        [Fact]
        public void BinaryUnsupportedMessage_GuidesToParseTool()
        {
            var method = typeof(AgentFileParseToolsService).GetMethod("BinaryUnsupportedMessage", BindingFlags.Static | BindingFlags.NonPublic)
                ?? throw new InvalidOperationException("未找到 BinaryUnsupportedMessage 私有方法");

            var message = (string)method.Invoke(null, new object?[] { "a.docx", "application/vnd.openxmlformats-officedocument.wordprocessingml.document" })!;

            Assert.StartsWith("❌ 读取失败", message);
            Assert.Contains("ParseRemoteFileAsync", message);
        }

        [Theory]
        [InlineData("a.docx", true)]
        [InlineData("a.pdf", true)]
        [InlineData("a.xlsx", true)]
        [InlineData("a.pptx", true)]
        [InlineData("a.png", true)]
        [InlineData("a.mp3", true)]
        [InlineData("a.html", false)]
        [InlineData("a.txt", false)]
        [InlineData("main.py", false)]
        [InlineData("a.svg", false)]
        [InlineData("a.zip", false)]
        public void IsParseableBinary_OnlyDocumentAndMediaExtensions_ReturnsTrue(string fileName, bool expected)
        {
            // Read 读到可解析二进制时自动转解析管线返回文本；文本/svg/未知二进制不走该分支
            var method = typeof(AgentFileParseToolsService).GetMethod("IsParseableBinary", BindingFlags.Static | BindingFlags.NonPublic)
                ?? throw new InvalidOperationException("未找到 IsParseableBinary 私有方法");

            var actual = (bool)method.Invoke(null, new object?[] { fileName })!;

            Assert.Equal(expected, actual);
        }

        #endregion
    }
}
