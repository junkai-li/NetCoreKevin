using System;
using Microsoft.EntityFrameworkCore.Migrations;
using MySql.EntityFrameworkCore.Metadata;

#nullable disable

namespace Kevin.EntityFrameworkCore.Migrations
{
    /// <inheritdoc />
    public partial class AddAIChatPlanAndTodo : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "t_a_i_chat_plan",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false, comment: "主键标识ID")
                        .Annotation("MySQL:ValueGenerationStrategy", MySQLValueGenerationStrategy.IdentityColumn),
                    a_i_chats_id = table.Column<long>(type: "bigint", nullable: false, comment: "会话id"),
                    session_json = table.Column<string>(type: "longtext", nullable: false, comment: "AgentSession序列化JSON"),
                    current_mode = table.Column<string>(type: "varchar(20)", nullable: false, comment: "当前模式"),
                    update_time = table.Column<DateTime>(type: "datetime(6)", nullable: false, comment: "更新时间"),
                    create_time = table.Column<DateTime>(type: "datetime(6)", nullable: false, comment: "创建时间"),
                    is_delete = table.Column<ulong>(type: "bit", nullable: false, comment: "是否删除"),
                    delete_time = table.Column<DateTime>(type: "datetime(6)", nullable: true, comment: "删除时间"),
                    row_version = table.Column<Guid>(type: "char(36)", nullable: true, comment: "行版本标记"),
                    xmin = table.Column<uint>(type: "int unsigned", nullable: false, comment: "行版本标记"),
                    tenant_id = table.Column<int>(type: "int", nullable: false, comment: "租户ID_Code"),
                    create_user_id = table.Column<long>(type: "bigint", nullable: false, comment: "创建人ID"),
                    delete_user_id = table.Column<long>(type: "bigint", nullable: true, comment: "删除人ID")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_t_a_i_chat_plan", x => x.id);
                    table.ForeignKey(
                        name: "FK_t_a_i_chat_plan_t_user_create_user_id",
                        column: x => x.create_user_id,
                        principalTable: "t_user",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_t_a_i_chat_plan_t_user_delete_user_id",
                        column: x => x.delete_user_id,
                        principalTable: "t_user",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                },
                comment: "AI会话规划状态")
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "t_a_i_chat_plan_todo",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false, comment: "主键标识ID")
                        .Annotation("MySQL:ValueGenerationStrategy", MySQLValueGenerationStrategy.IdentityColumn),
                    a_i_chats_id = table.Column<long>(type: "bigint", nullable: false, comment: "会话id"),
                    todo_id = table.Column<int>(type: "int", nullable: false, comment: "待办Id(provider内部Id)"),
                    title = table.Column<string>(type: "longtext", nullable: false, comment: "待办标题"),
                    description = table.Column<string>(type: "longtext", nullable: true, comment: "待办说明"),
                    is_complete = table.Column<ulong>(type: "bit", nullable: false, comment: "是否完成"),
                    update_time = table.Column<DateTime>(type: "datetime(6)", nullable: false, comment: "更新时间"),
                    create_time = table.Column<DateTime>(type: "datetime(6)", nullable: false, comment: "创建时间"),
                    is_delete = table.Column<ulong>(type: "bit", nullable: false, comment: "是否删除"),
                    delete_time = table.Column<DateTime>(type: "datetime(6)", nullable: true, comment: "删除时间"),
                    row_version = table.Column<Guid>(type: "char(36)", nullable: true, comment: "行版本标记"),
                    xmin = table.Column<uint>(type: "int unsigned", nullable: false, comment: "行版本标记"),
                    tenant_id = table.Column<int>(type: "int", nullable: false, comment: "租户ID_Code"),
                    create_user_id = table.Column<long>(type: "bigint", nullable: false, comment: "创建人ID"),
                    delete_user_id = table.Column<long>(type: "bigint", nullable: true, comment: "删除人ID")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_t_a_i_chat_plan_todo", x => x.id);
                    table.ForeignKey(
                        name: "FK_t_a_i_chat_plan_todo_t_user_create_user_id",
                        column: x => x.create_user_id,
                        principalTable: "t_user",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_t_a_i_chat_plan_todo_t_user_delete_user_id",
                        column: x => x.delete_user_id,
                        principalTable: "t_user",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                },
                comment: "AI会话待办明细")
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_t_a_i_chat_plan_a_i_chats_id",
                table: "t_a_i_chat_plan",
                column: "a_i_chats_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_t_a_i_chat_plan_create_time",
                table: "t_a_i_chat_plan",
                column: "create_time");

            migrationBuilder.CreateIndex(
                name: "IX_t_a_i_chat_plan_create_user_id",
                table: "t_a_i_chat_plan",
                column: "create_user_id");

            migrationBuilder.CreateIndex(
                name: "IX_t_a_i_chat_plan_delete_time",
                table: "t_a_i_chat_plan",
                column: "delete_time");

            migrationBuilder.CreateIndex(
                name: "IX_t_a_i_chat_plan_delete_user_id",
                table: "t_a_i_chat_plan",
                column: "delete_user_id");

            migrationBuilder.CreateIndex(
                name: "IX_t_a_i_chat_plan_tenant_id",
                table: "t_a_i_chat_plan",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_t_a_i_chat_plan_update_time",
                table: "t_a_i_chat_plan",
                column: "update_time");

            migrationBuilder.CreateIndex(
                name: "IX_t_a_i_chat_plan_todo_create_time",
                table: "t_a_i_chat_plan_todo",
                column: "create_time");

            migrationBuilder.CreateIndex(
                name: "IX_t_a_i_chat_plan_todo_create_user_id",
                table: "t_a_i_chat_plan_todo",
                column: "create_user_id");

            migrationBuilder.CreateIndex(
                name: "IX_t_a_i_chat_plan_todo_delete_time",
                table: "t_a_i_chat_plan_todo",
                column: "delete_time");

            migrationBuilder.CreateIndex(
                name: "IX_t_a_i_chat_plan_todo_delete_user_id",
                table: "t_a_i_chat_plan_todo",
                column: "delete_user_id");

            migrationBuilder.CreateIndex(
                name: "IX_t_a_i_chat_plan_todo_tenant_id",
                table: "t_a_i_chat_plan_todo",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_t_a_i_chat_plan_todo_update_time",
                table: "t_a_i_chat_plan_todo",
                column: "update_time");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "t_a_i_chat_plan");

            migrationBuilder.DropTable(
                name: "t_a_i_chat_plan_todo");
        }
    }
}
