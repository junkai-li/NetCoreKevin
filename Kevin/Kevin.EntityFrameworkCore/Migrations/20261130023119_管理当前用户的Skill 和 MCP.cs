using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Kevin.EntityFrameworkCore.Migrations
{
    /// <inheritdoc />
    public partial class 管理当前用户的Skill和MCP : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<int>(
                name: "overlapping_tokens",
                table: "t_a_i_kmss",
                type: "int",
                nullable: false,
                defaultValue: 80,
                comment: "overlapping_tokens",
                oldClrType: typeof(int),
                oldType: "int",
                oldDefaultValue: 49,
                oldComment: "overlapping_tokens");

            migrationBuilder.AlterColumn<int>(
                name: "max_tokens_per_paragraph",
                table: "t_a_i_kmss",
                type: "int",
                nullable: false,
                defaultValue: 500,
                comment: "max_tokens_per_paragraph",
                oldClrType: typeof(int),
                oldType: "int",
                oldDefaultValue: 299,
                oldComment: "max_tokens_per_paragraph");

            migrationBuilder.AlterColumn<int>(
                name: "max_tokens_per_line",
                table: "t_a_i_kmss",
                type: "int",
                nullable: false,
                defaultValue: 120,
                comment: "max_tokens_per_line",
                oldClrType: typeof(int),
                oldType: "int",
                oldDefaultValue: 99,
                oldComment: "max_tokens_per_line");

            migrationBuilder.InsertData(
                table: "t_a_i_skill_tool_management",
                columns: new[] { "id", "active_status", "class_method", "create_time", "create_user_id", "delete_time", "delete_user_id", "description", "is_delete", "is_system", "mcp_arguments", "mcp_command", "mcp_environment", "mcp_headers", "mcp_selected_tools", "mcp_tools", "mcp_type", "mcp_url", "name", "row_version", "skill_tool_type", "tenant_id", "update_time", "update_user_id", "xmin" },
                values: new object[] { 4514141254257227755L, 1, "AISkillToolManagement.AgentManage", new DateTime(2020, 1, 1, 0, 0, 1, 0, DateTimeKind.Unspecified), 4514140314251222771L, null, null, "管理当前用户的Skill 和 MCP", 0ul, 1ul, "", "", "", "", "", "", "", "", "管理 Skill 和 MCP", null, 1, 1000, null, null, 0u });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                table: "t_a_i_skill_tool_management",
                keyColumn: "id",
                keyValue: 4514141254257227755L);

            migrationBuilder.AlterColumn<int>(
                name: "overlapping_tokens",
                table: "t_a_i_kmss",
                type: "int",
                nullable: false,
                defaultValue: 49,
                comment: "overlapping_tokens",
                oldClrType: typeof(int),
                oldType: "int",
                oldDefaultValue: 80,
                oldComment: "overlapping_tokens");

            migrationBuilder.AlterColumn<int>(
                name: "max_tokens_per_paragraph",
                table: "t_a_i_kmss",
                type: "int",
                nullable: false,
                defaultValue: 299,
                comment: "max_tokens_per_paragraph",
                oldClrType: typeof(int),
                oldType: "int",
                oldDefaultValue: 500,
                oldComment: "max_tokens_per_paragraph");

            migrationBuilder.AlterColumn<int>(
                name: "max_tokens_per_line",
                table: "t_a_i_kmss",
                type: "int",
                nullable: false,
                defaultValue: 99,
                comment: "max_tokens_per_line",
                oldClrType: typeof(int),
                oldType: "int",
                oldDefaultValue: 120,
                oldComment: "max_tokens_per_line");
        }
    }
}
