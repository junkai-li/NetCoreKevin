using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace Kevin.EntityFrameworkCore.Migrations
{
    /// <inheritdoc />
    public partial class AddAIFileToolPreview : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.InsertData(
                table: "t_a_i_skill_tool_management",
                columns: new[] { "id", "active_status", "class_method", "create_time", "create_user_id", "delete_time", "delete_user_id", "description", "is_delete", "is_system", "mcp_arguments", "mcp_command", "mcp_environment", "mcp_headers", "mcp_selected_tools", "mcp_tools", "mcp_type", "mcp_url", "name", "row_version", "skill_tool_type", "tenant_id", "update_time", "update_user_id", "xmin" },
                values: new object[,]
                {
                    { 4514141254257227759L, 1, "AIFileToolService.SaveFileContent", new DateTime(2020, 1, 1, 0, 0, 1, 0, DateTimeKind.Unspecified), 4514140314251222771L, null, null, "保存文件并返回远程访问 URL，同时登记文件记录并关联当前对话", 0ul, 1ul, "", "", "", "", "", "", "", "", "保存文件并返回远程URL", null, 1, 1000, null, null, 0u },
                    { 4514141254257227760L, 1, "AIFileToolService.SaveFileContentPreview", new DateTime(2020, 1, 1, 0, 0, 1, 0, DateTimeKind.Unspecified), 4514140314251222771L, null, null, "站内预览模式：保存文件并登记文件记录关联当前对话，仅支持前端对话内预览，不返回远程 URL，返回固定 JSON 格式供前端展示预览入口", 0ul, 1ul, "", "", "", "", "", "", "", "", "站内预览模式", null, 1, 1000, null, null, 0u }
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                table: "t_a_i_skill_tool_management",
                keyColumn: "id",
                keyValue: 4514141254257227759L);

            migrationBuilder.DeleteData(
                table: "t_a_i_skill_tool_management",
                keyColumn: "id",
                keyValue: 4514141254257227760L);
        }
    }
}
