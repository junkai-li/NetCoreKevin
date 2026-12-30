using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Kevin.EntityFrameworkCore.Migrations
{
    /// <inheritdoc />
    public partial class RemoveAISkillCallLogRedundantColumns : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "arguments",
                table: "t_a_i_skill_call_log");

            migrationBuilder.DropColumn(
                name: "chat_name",
                table: "t_a_i_skill_call_log");

            migrationBuilder.DropColumn(
                name: "result_summary",
                table: "t_a_i_skill_call_log");

            migrationBuilder.DropColumn(
                name: "user_name",
                table: "t_a_i_skill_call_log");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "arguments",
                table: "t_a_i_skill_call_log",
                type: "longtext",
                nullable: true,
                comment: "调用参数");

            migrationBuilder.AddColumn<string>(
                name: "chat_name",
                table: "t_a_i_skill_call_log",
                type: "varchar(500)",
                maxLength: 500,
                nullable: true,
                comment: "对话名称");

            migrationBuilder.AddColumn<string>(
                name: "result_summary",
                table: "t_a_i_skill_call_log",
                type: "longtext",
                nullable: true,
                comment: "调用结果摘要");

            migrationBuilder.AddColumn<string>(
                name: "user_name",
                table: "t_a_i_skill_call_log",
                type: "varchar(100)",
                maxLength: 100,
                nullable: false,
                defaultValue: "",
                comment: "操作人名称");
        }
    }
}
