using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading;
using System.Threading.Tasks;
using NetCore.Util;

namespace Kevin.Common.Helper.FileHandleTools;

/// <summary>
/// 远程文件按字节区间读取的结果。
/// </summary>
/// <param name="Bytes">本次实际读到的字节</param>
/// <param name="Start">本次实际起始偏移（服务器支持 Range 时以 Content-Range 为准）</param>
/// <param name="TotalLength">文件总字节数，无法确定时为 -1</param>
/// <param name="MimeType">内容类型，Content-Type 缺失或为 octet-stream 时按 URL 扩展名推断</param>
/// <param name="Charset">Content-Type 声明的字符集，可能为空</param>
/// <param name="RangeSupported">服务器是否按 Range 返回 206</param>
public sealed record RemoteFileRange(
    byte[] Bytes,
    long Start,
    long TotalLength,
    string MimeType,
    string? Charset,
    bool RangeSupported);

/// <summary>
/// 远程文件按字节区间（HTTP Range）读取：一次只取一段，避免大文件整读进内存，
/// 也避免一次工具结果超限被截断后无法继续读取后续内容。
/// <para>
/// 服务器不支持 Range（忽略 Range 头返回 200 全量）时本地跳过前缀字节再截取同样区间，
/// 语义与 206 分支保持一致；服务器返回 416 时按 Content-Range 里的总长度给出"已读完"信息。
/// </para>
/// <para>
/// 不启用自动解压：压缩传输会改变字节偏移语义，分段读取必须以文件原始字节为准。
/// </para>
/// </summary>
public static class RemoteFileRangeReader
{
    /// <summary>单次区间读取的字节上限（512KB），防止一次调用把内存与上下文撑爆</summary>
    public const int MaxRangeBytes = 512 * 1024;

    /// <summary>区间读取的默认超时（秒）</summary>
    private const int DefaultTimeoutSeconds = 100;

    private static readonly HttpClient _httpClient = new HttpClient(new HttpClientHandler
    {
        AutomaticDecompression = DecompressionMethods.None
    })
    {
        Timeout = TimeSpan.FromSeconds(DefaultTimeoutSeconds)
    };

    /// <summary>
    /// 读取 [start, start+maxBytes) 区间。总长度未知时为 -1，调用方据此判断是否还能继续读。
    /// </summary>
    public static Task<RemoteFileRange> ReadAsync(string url, long start, int maxBytes, CancellationToken cancellationToken = default)
        => ReadAsync(url, start, maxBytes, null, cancellationToken);

    /// <summary>
    /// 读取 [start, start+maxBytes) 区间（可注入 HttpClient，便于测试替换传输层）。
    /// </summary>
    public static async Task<RemoteFileRange> ReadAsync(
        string url,
        long start,
        int maxBytes,
        HttpClient? httpClient,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(url))
            throw new ArgumentException("URL 不能为空", nameof(url));

        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
            throw new ArgumentException("URL 格式非法", nameof(url));

        if (start < 0)
            start = 0;
        if (maxBytes <= 0)
            maxBytes = MaxRangeBytes;
        maxBytes = Math.Min(maxBytes, MaxRangeBytes);

        var client = httpClient ?? _httpClient;
        using var request = new HttpRequestMessage(HttpMethod.Get, uri);
        // 结束位置是闭区间，start=0 时也要发 Range：借 206 响应拿到文件总长度
        request.Headers.Range = new RangeHeaderValue(start, start + maxBytes - 1);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/octet-stream"));

        using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);

        var contentType = response.Content.Headers.ContentType;
        var mime = contentType?.MediaType;
        if (string.IsNullOrWhiteSpace(mime) || string.Equals(mime, "application/octet-stream", StringComparison.OrdinalIgnoreCase))
        {
            mime = FileHelper.GuessMimeByExtension(url);
        }
        var charset = contentType?.CharSet;
        var contentRange = response.Content.Headers.ContentRange;

        // 416：起点已越过文件末尾，用 Content-Range: bytes */total 告知总长度，本次无字节返回
        if (response.StatusCode == HttpStatusCode.RequestedRangeNotSatisfiable)
        {
            return new RemoteFileRange(Array.Empty<byte>(), start, contentRange?.Length ?? -1, mime ?? "application/octet-stream", charset, true);
        }

        response.EnsureSuccessStatusCode();

        var isPartial = response.StatusCode == HttpStatusCode.PartialContent;
        // 响应体在文件中的起始位置：有 Content-Range 时以它为准，否则是整文件 200（从 0 开始）
        var responseBegin = contentRange?.From ?? 0;
        var effectiveStart = Math.Max(start, responseBegin);
        var skipBytes = effectiveStart - responseBegin;
        var totalLength = contentRange?.Length
            ?? (isPartial ? -1 : response.Content.Headers.ContentLength ?? -1);

        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);

        if (skipBytes > 0)
        {
            await SkipAsync(stream, skipBytes, cancellationToken).ConfigureAwait(false);
        }

        var bytes = await ReadExactlyAsync(stream, maxBytes, cancellationToken).ConfigureAwait(false);

        return new RemoteFileRange(bytes, effectiveStart, totalLength, mime ?? "application/octet-stream", charset, isPartial);
    }

    /// <summary>
    /// 计算可安全按 UTF-8 解码的字节数：末尾被区间切断的多字节字符整体留给下一段，
    /// 否则会在两段接缝处解码出替换字符（U+FFFD）。
    /// 末尾是非法/损坏字节序列时原样返回全部长度，避免反复回退导致读不动。
    /// </summary>
    public static int GetSafeUtf8Length(ReadOnlySpan<byte> bytes)
    {
        var count = bytes.Length;
        // 一个 UTF-8 字符最多 4 字节，最多往回找 4 个位置即可判断末字符是否完整
        for (var index = count - 1; index >= 0 && index >= count - 4; index--)
        {
            var current = bytes[index];
            if ((current & 0xC0) == 0x80)
            {
                continue; // 续字节（10xxxxxx），继续往前找起始字节
            }

            var expectedLength = current switch
            {
                < 0x80 => 1,
                >= 0xF0 => 4,
                >= 0xE0 => 3,
                >= 0xC0 => 2,
                _ => 1
            };
            return count - index >= expectedLength ? count : index;
        }
        return count;
    }

    /// <summary>从流里跳过指定字节数（服务器忽略 Range 时对齐偏移）</summary>
    private static async Task SkipAsync(Stream stream, long bytesToSkip, CancellationToken cancellationToken)
    {
        var buffer = new byte[8192];
        var remaining = bytesToSkip;
        while (remaining > 0)
        {
            var read = await stream.ReadAsync(buffer.AsMemory(0, (int)Math.Min(buffer.Length, remaining)), cancellationToken).ConfigureAwait(false);
            if (read <= 0)
            {
                break; // 流提前结束，实际可读字节不足，交给上层按空/短分片处理
            }
            remaining -= read;
        }
    }

    /// <summary>最多读取 maxBytes 字节，读不满时按实际长度返回</summary>
    private static async Task<byte[]> ReadExactlyAsync(Stream stream, int maxBytes, CancellationToken cancellationToken)
    {
        var buffer = new byte[maxBytes];
        var readTotal = 0;
        while (readTotal < maxBytes)
        {
            var read = await stream.ReadAsync(buffer.AsMemory(readTotal, maxBytes - readTotal), cancellationToken).ConfigureAwait(false);
            if (read <= 0)
            {
                break;
            }
            readTotal += read;
        }
        if (readTotal < buffer.Length)
        {
            Array.Resize(ref buffer, readTotal);
        }
        return buffer;
    }
}
