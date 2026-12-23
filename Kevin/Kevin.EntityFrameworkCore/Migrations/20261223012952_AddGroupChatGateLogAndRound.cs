using System;
using Microsoft.EntityFrameworkCore.Migrations;
using MySql.EntityFrameworkCore.Metadata;

#nullable disable

namespace Kevin.EntityFrameworkCore.Migrations
{
    /// <inheritdoc />
    public partial class AddGroupChatGateLogAndRound : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "round",
                table: "t_a_i_chat_historys",
                type: "int",
                nullable: true,
                comment: "群聊发言轮次");

            migrationBuilder.CreateTable(
                name: "t_a_i_group_chat_gate_log",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false, comment: "主键标识ID")
                        .Annotation("MySQL:ValueGenerationStrategy", MySQLValueGenerationStrategy.IdentityColumn),
                    a_i_chats_id = table.Column<long>(type: "bigint", nullable: false, comment: "群聊会话Id"),
                    round = table.Column<int>(type: "int", nullable: false, defaultValue: 0, comment: "决策轮次，0为开场规划，1..N为门控判断"),
                    decision = table.Column<string>(type: "varchar(100)", maxLength: 100, nullable: false, comment: "决策结果"),
                    nominated_app_id = table.Column<long>(type: "bigint", nullable: true, comment: "被点名接力成员Id"),
                    nominated_name = table.Column<string>(type: "varchar(200)", maxLength: 200, nullable: true, comment: "被点名接力成员名称"),
                    summary = table.Column<string>(type: "varchar(2000)", maxLength: 2000, nullable: true, comment: "决策说明"),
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
                    table.PrimaryKey("PK_t_a_i_group_chat_gate_log", x => x.id);
                    table.ForeignKey(
                        name: "FK_t_a_i_group_chat_gate_log_t_a_i_chats_a_i_chats_id",
                        column: x => x.a_i_chats_id,
                        principalTable: "t_a_i_chats",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_t_a_i_group_chat_gate_log_t_user_create_user_id",
                        column: x => x.create_user_id,
                        principalTable: "t_user",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_t_a_i_group_chat_gate_log_t_user_delete_user_id",
                        column: x => x.delete_user_id,
                        principalTable: "t_user",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_t_a_i_group_chat_gate_log_t_user_update_user_id",
                        column: x => x.update_user_id,
                        principalTable: "t_user",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                },
                comment: "群聊协调决策日志")
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_t_a_i_group_chat_gate_log_a_i_chats_id",
                table: "t_a_i_group_chat_gate_log",
                column: "a_i_chats_id");

            migrationBuilder.CreateIndex(
                name: "IX_t_a_i_group_chat_gate_log_create_time",
                table: "t_a_i_group_chat_gate_log",
                column: "create_time");

            migrationBuilder.CreateIndex(
                name: "IX_t_a_i_group_chat_gate_log_create_user_id",
                table: "t_a_i_group_chat_gate_log",
                column: "create_user_id");

            migrationBuilder.CreateIndex(
                name: "IX_t_a_i_group_chat_gate_log_delete_time",
                table: "t_a_i_group_chat_gate_log",
                column: "delete_time");

            migrationBuilder.CreateIndex(
                name: "IX_t_a_i_group_chat_gate_log_delete_user_id",
                table: "t_a_i_group_chat_gate_log",
                column: "delete_user_id");

            migrationBuilder.CreateIndex(
                name: "IX_t_a_i_group_chat_gate_log_tenant_id",
                table: "t_a_i_group_chat_gate_log",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_t_a_i_group_chat_gate_log_update_time",
                table: "t_a_i_group_chat_gate_log",
                column: "update_time");

            migrationBuilder.CreateIndex(
                name: "IX_t_a_i_group_chat_gate_log_update_user_id",
                table: "t_a_i_group_chat_gate_log",
                column: "update_user_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "t_a_i_group_chat_gate_log");

            migrationBuilder.DropColumn(
                name: "round",
                table: "t_a_i_chat_historys");
        }
    }
}
