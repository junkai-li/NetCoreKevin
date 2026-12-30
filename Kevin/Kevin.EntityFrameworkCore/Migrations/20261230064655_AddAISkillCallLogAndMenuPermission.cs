using System;
using Microsoft.EntityFrameworkCore.Migrations;
using MySql.EntityFrameworkCore.Metadata;

#nullable disable

namespace Kevin.EntityFrameworkCore.Migrations
{
    /// <inheritdoc />
    public partial class AddAISkillCallLogAndMenuPermission : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "t_a_i_skill_call_log",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false, comment: "主键标识ID")
                        .Annotation("MySQL:ValueGenerationStrategy", MySQLValueGenerationStrategy.IdentityColumn),
                    user_id = table.Column<long>(type: "bigint", nullable: false, comment: "操作人Id"),
                    user_name = table.Column<string>(type: "varchar(100)", maxLength: 100, nullable: false, comment: "操作人名称"),
                    app_id = table.Column<long>(type: "bigint", nullable: true, comment: "智能体Id"),
                    app_name = table.Column<string>(type: "varchar(200)", maxLength: 200, nullable: false, comment: "智能体名称"),
                    a_i_chats_id = table.Column<long>(type: "bigint", nullable: false, comment: "对话Id"),
                    chat_name = table.Column<string>(type: "varchar(500)", maxLength: 500, nullable: true, comment: "对话名称"),
                    a_i_chat_historys_id = table.Column<long>(type: "bigint", nullable: true, comment: "聊天记录Id"),
                    skill_name = table.Column<string>(type: "varchar(200)", maxLength: 200, nullable: false, comment: "技能名称"),
                    tool_name = table.Column<string>(type: "varchar(200)", maxLength: 200, nullable: false, comment: "调用工具名"),
                    skill_type = table.Column<string>(type: "varchar(30)", maxLength: 30, nullable: false, comment: "技能类型"),
                    arguments = table.Column<string>(type: "longtext", nullable: true, comment: "调用参数"),
                    result_summary = table.Column<string>(type: "longtext", nullable: true, comment: "调用结果摘要"),
                    duration_ms = table.Column<double>(type: "double", nullable: false, comment: "响应耗时（毫秒）"),
                    is_success = table.Column<ulong>(type: "bit", nullable: false, comment: "是否调用成功"),
                    error_message = table.Column<string>(type: "varchar(500)", maxLength: 500, nullable: true, comment: "失败原因"),
                    create_time = table.Column<DateTime>(type: "datetime(6)", nullable: false, comment: "创建时间"),
                    is_delete = table.Column<ulong>(type: "bit", nullable: false, comment: "是否删除"),
                    delete_time = table.Column<DateTime>(type: "datetime(6)", nullable: true, comment: "删除时间"),
                    row_version = table.Column<Guid>(type: "char(36)", nullable: true, comment: "行版本标记"),
                    xmin = table.Column<uint>(type: "int unsigned", nullable: false, comment: "行版本标记"),
                    tenant_id = table.Column<int>(type: "int", nullable: false, comment: "租户ID_Code")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_t_a_i_skill_call_log", x => x.id);
                },
                comment: "AI 技能调用日志")
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.InsertData(
                table: "t_permission",
                columns: new[] { "id", "action", "action_name", "area", "area_name", "create_time", "create_user_id", "delete_time", "delete_user_id", "full_name", "http_method", "icon", "is_delete", "is_manual", "module", "module_name", "permission_type", "seq", "tenant_id", "update_user_id", "updated_time" },
                values: new object[] { "1000/Menu/AIManagement/AISkillCallLog", "AISkillCallLog", "技能调用日志", "Menu", "菜单", new DateTime(2020, 1, 1, 0, 0, 1, 0, DateTimeKind.Unspecified), 4514140314251222771L, null, null, "菜单/AI管理/技能调用日志", null, null, 0ul, 1ul, "AIManagement", "AI管理", 1, null, 1000, null, null });

            migrationBuilder.CreateIndex(
                name: "IX_t_a_i_skill_call_log_create_time",
                table: "t_a_i_skill_call_log",
                column: "create_time");

            migrationBuilder.CreateIndex(
                name: "IX_t_a_i_skill_call_log_delete_time",
                table: "t_a_i_skill_call_log",
                column: "delete_time");

            migrationBuilder.CreateIndex(
                name: "IX_t_a_i_skill_call_log_skill_name_skill_type",
                table: "t_a_i_skill_call_log",
                columns: new[] { "skill_name", "skill_type" });

            migrationBuilder.CreateIndex(
                name: "IX_t_a_i_skill_call_log_tenant_id",
                table: "t_a_i_skill_call_log",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_t_a_i_skill_call_log_tenant_id_create_time",
                table: "t_a_i_skill_call_log",
                columns: new[] { "tenant_id", "create_time" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "t_a_i_skill_call_log");

            migrationBuilder.DeleteData(
                table: "t_permission",
                keyColumn: "id",
                keyValue: "1000/Menu/AIManagement/AISkillCallLog");
        }
    }
}
