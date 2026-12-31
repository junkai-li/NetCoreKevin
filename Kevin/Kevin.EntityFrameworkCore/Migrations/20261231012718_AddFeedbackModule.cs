using System;
using Microsoft.EntityFrameworkCore.Migrations;
using MySql.EntityFrameworkCore.Metadata;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace Kevin.EntityFrameworkCore.Migrations
{
    /// <inheritdoc />
    public partial class AddFeedbackModule : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "t_feedback",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false, comment: "主键标识ID")
                        .Annotation("MySQL:ValueGenerationStrategy", MySQLValueGenerationStrategy.IdentityColumn),
                    category = table.Column<int>(type: "int", nullable: false, comment: "反馈类别"),
                    title = table.Column<string>(type: "varchar(100)", maxLength: 100, nullable: false, comment: "标题"),
                    content = table.Column<string>(type: "longtext", nullable: false, comment: "内容"),
                    status = table.Column<int>(type: "int", nullable: false, comment: "处理状态"),
                    handle_remark = table.Column<string>(type: "varchar(1000)", maxLength: 1000, nullable: true, comment: "管理员处理说明"),
                    handle_user_id = table.Column<long>(type: "bigint", nullable: true, comment: "处理人Id"),
                    handle_time = table.Column<DateTime>(type: "datetime(6)", nullable: true, comment: "处理时间"),
                    create_time = table.Column<DateTime>(type: "datetime(6)", nullable: false, comment: "创建时间"),
                    is_delete = table.Column<ulong>(type: "bit", nullable: false, comment: "是否删除"),
                    delete_time = table.Column<DateTime>(type: "datetime(6)", nullable: true, comment: "删除时间"),
                    row_version = table.Column<Guid>(type: "char(36)", nullable: true, comment: "行版本标记"),
                    xmin = table.Column<uint>(type: "int unsigned", nullable: false, comment: "行版本标记"),
                    tenant_id = table.Column<int>(type: "int", nullable: false, comment: "租户ID_Code"),
                    update_time = table.Column<DateTime>(type: "datetime(6)", nullable: true, comment: "更新时间"),
                    create_user_id = table.Column<long>(type: "bigint", nullable: false, comment: "创建人ID"),
                    update_user_id = table.Column<long>(type: "bigint", nullable: true, comment: "编辑人ID"),
                    delete_user_id = table.Column<long>(type: "bigint", nullable: true, comment: "删除人ID")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_t_feedback", x => x.id);
                    table.ForeignKey(
                        name: "FK_t_feedback_t_user_create_user_id",
                        column: x => x.create_user_id,
                        principalTable: "t_user",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_t_feedback_t_user_delete_user_id",
                        column: x => x.delete_user_id,
                        principalTable: "t_user",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_t_feedback_t_user_update_user_id",
                        column: x => x.update_user_id,
                        principalTable: "t_user",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                },
                comment: "优化建议反馈表")
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.InsertData(
                table: "t_a_i_skill_tool_management",
                columns: new[] { "id", "active_status", "class_method", "create_time", "create_user_id", "delete_time", "delete_user_id", "description", "is_delete", "is_system", "mcp_arguments", "mcp_command", "mcp_environment", "mcp_headers", "mcp_selected_tools", "mcp_tools", "mcp_type", "mcp_url", "name", "row_version", "skill_tool_type", "tenant_id", "update_time", "update_user_id", "xmin" },
                values: new object[,]
                {
                    { 4514141254257227756L, 1, "IFeedbackService.AgentCreate", new DateTime(2020, 1, 1, 0, 0, 1, 0, DateTimeKind.Unspecified), 4514140314251222771L, null, null, "提交优化建议/反馈（功能建议、优化建议、问题反馈、投诉、其他），可附带图片或视频 URL", 0ul, 1ul, "", "", "", "", "", "", "", "", "提交优化建议", null, 1, 1000, null, null, 0u },
                    { 4514141254257227757L, 1, "IFeedbackService.AgentDelete", new DateTime(2020, 1, 1, 0, 0, 1, 0, DateTimeKind.Unspecified), 4514140314251222771L, null, null, "删除当前用户自己提交的优化建议", 0ul, 1ul, "", "", "", "", "", "", "", "", "删除优化建议", null, 1, 1000, null, null, 0u },
                    { 4514141254257227758L, 1, "IFeedbackService.AgentGetMy", new DateTime(2020, 1, 1, 0, 0, 1, 0, DateTimeKind.Unspecified), 4514140314251222771L, null, null, "查询当前用户自己提交的优化建议列表，支持按关键词、处理状态、类别筛选和分页", 0ul, 1ul, "", "", "", "", "", "", "", "", "查询优化建议", null, 1, 1000, null, null, 0u }
                });

            migrationBuilder.InsertData(
                table: "t_permission",
                columns: new[] { "id", "action", "action_name", "area", "area_name", "create_time", "create_user_id", "delete_time", "delete_user_id", "full_name", "http_method", "icon", "is_delete", "is_manual", "module", "module_name", "permission_type", "seq", "tenant_id", "update_user_id", "updated_time" },
                values: new object[,]
                {
                    { "1000/Menu/MyMenu/MyFeedback", "MyFeedback", "优化建议", "Menu", "菜单", new DateTime(2020, 1, 1, 0, 0, 1, 0, DateTimeKind.Unspecified), 4514140314251222771L, null, null, "菜单/我的/优化建议", null, null, 0ul, 1ul, "MyMenu", "我的", 1, null, 1000, null, null },
                    { "1000/Menu/SystemSettings/SystemFeedback", "SystemFeedback", "优化建议管理", "Menu", "菜单", new DateTime(2020, 1, 1, 0, 0, 1, 0, DateTimeKind.Unspecified), 4514140314251222771L, null, null, "菜单/系统管理/优化建议管理", null, null, 0ul, 1ul, "SystemSettings", "系统管理", 1, null, 1000, null, null }
                });

            migrationBuilder.CreateIndex(
                name: "IX_t_feedback_create_time",
                table: "t_feedback",
                column: "create_time");

            migrationBuilder.CreateIndex(
                name: "IX_t_feedback_create_user_id",
                table: "t_feedback",
                column: "create_user_id");

            migrationBuilder.CreateIndex(
                name: "IX_t_feedback_delete_time",
                table: "t_feedback",
                column: "delete_time");

            migrationBuilder.CreateIndex(
                name: "IX_t_feedback_delete_user_id",
                table: "t_feedback",
                column: "delete_user_id");

            migrationBuilder.CreateIndex(
                name: "IX_t_feedback_status",
                table: "t_feedback",
                column: "status");

            migrationBuilder.CreateIndex(
                name: "IX_t_feedback_tenant_id",
                table: "t_feedback",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_t_feedback_tenant_id_create_user_id",
                table: "t_feedback",
                columns: new[] { "tenant_id", "create_user_id" });

            migrationBuilder.CreateIndex(
                name: "IX_t_feedback_update_time",
                table: "t_feedback",
                column: "update_time");

            migrationBuilder.CreateIndex(
                name: "IX_t_feedback_update_user_id",
                table: "t_feedback",
                column: "update_user_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "t_feedback");

            migrationBuilder.DeleteData(
                table: "t_a_i_skill_tool_management",
                keyColumn: "id",
                keyValue: 4514141254257227756L);

            migrationBuilder.DeleteData(
                table: "t_a_i_skill_tool_management",
                keyColumn: "id",
                keyValue: 4514141254257227757L);

            migrationBuilder.DeleteData(
                table: "t_a_i_skill_tool_management",
                keyColumn: "id",
                keyValue: 4514141254257227758L);

            migrationBuilder.DeleteData(
                table: "t_permission",
                keyColumn: "id",
                keyValue: "1000/Menu/MyMenu/MyFeedback");

            migrationBuilder.DeleteData(
                table: "t_permission",
                keyColumn: "id",
                keyValue: "1000/Menu/SystemSettings/SystemFeedback");
        }
    }
}
