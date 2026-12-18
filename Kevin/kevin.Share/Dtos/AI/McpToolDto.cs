using System.ComponentModel;

namespace kevin.Domain.Share.Dtos.AI
{
    /// <summary>
    /// Mcp测试连接返回的单个工具信息
    /// </summary>
    public class McpToolDto
    {
        /// <summary>
        /// 工具名称
        /// </summary>
        [Description("工具名称")]
        public string Name { get; set; } = "";

        /// <summary>
        /// 工具描述
        /// </summary>
        [Description("工具描述")]
        public string? Description { get; set; }

        /// <summary>
        /// 入参 JSON Schema（MCP tools/list 返回的 inputSchema 原始 JSON）
        /// </summary>
        [Description("入参 JSON Schema")]
        public string? InputSchema { get; set; }

        /// <summary>
        /// 返回 JSON Schema（MCP tools/list 返回的 outputSchema 原始 JSON；工具未声明时为空）
        /// </summary>
        [Description("返回 JSON Schema")]
        public string? ReturnSchema { get; set; }

        /// <summary>
        /// 调用示例（标准 MCP tools/call 请求，arguments 根据入参 Schema 自动生成）
        /// </summary>
        [Description("调用示例")]
        public string? CallExample { get; set; }
    }
}
