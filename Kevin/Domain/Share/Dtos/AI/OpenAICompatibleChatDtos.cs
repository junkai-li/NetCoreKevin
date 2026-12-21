using System.Text.Json.Serialization;

namespace kevin.Domain.Share.Dtos.AI
{
    #region 响应模型（官方托管端点复用：协议请求解析与流式帧由官方处理器负责，这里只保留自建响应）

    /// <summary>模型列表：GET /v1/models 响应</summary>
    public class OpenAICompatibleModelList
    {
        [JsonPropertyName("object")]
        public string Object { get; set; } = "list";

        [JsonPropertyName("data")]
        public List<OpenAICompatibleModelItem> Data { get; set; } = new();
    }

    public class OpenAICompatibleModelItem
    {
        [JsonPropertyName("id")]
        public string Id { get; set; } = "";

        [JsonPropertyName("object")]
        public string Object { get; set; } = "model";

        [JsonPropertyName("created")]
        public long Created { get; set; }

        [JsonPropertyName("owned_by")]
        public string OwnedBy { get; set; } = "net_ai_web";
    }

    /// <summary>OpenAI 风格错误响应：{"error":{"message","type","param","code"}}</summary>
    public class OpenAICompatibleErrorResponse
    {
        [JsonPropertyName("error")]
        public OpenAICompatibleErrorBody Error { get; set; } = new();
    }

    public class OpenAICompatibleErrorBody
    {
        [JsonPropertyName("message")]
        public string Message { get; set; } = "";

        [JsonPropertyName("type")]
        public string Type { get; set; } = "invalid_request_error";

        [JsonPropertyName("param")]
        public string? Param { get; set; }

        [JsonPropertyName("code")]
        public string? Code { get; set; }
    }

    #endregion
}
