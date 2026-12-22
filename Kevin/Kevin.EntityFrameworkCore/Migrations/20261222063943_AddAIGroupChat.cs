using System;
using Microsoft.EntityFrameworkCore.Migrations;
using MySql.EntityFrameworkCore.Metadata;

#nullable disable

namespace Kevin.EntityFrameworkCore.Migrations
{
    /// <inheritdoc />
    public partial class AddAIGroupChat : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<long>(
                name: "group_chat_id",
                table: "t_a_i_chats",
                type: "bigint",
                nullable: true,
                comment: "群聊Id");

            migrationBuilder.AddColumn<long>(
                name: "author_app_id",
                table: "t_a_i_chat_historys",
                type: "bigint",
                nullable: true,
                comment: "发言智能体Id");

            migrationBuilder.AddColumn<string>(
                name: "author_name",
                table: "t_a_i_chat_historys",
                type: "varchar(200)",
                maxLength: 200,
                nullable: true,
                comment: "发言人名称");

            migrationBuilder.CreateTable(
                name: "t_a_i_group_chats",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false, comment: "主键标识ID")
                        .Annotation("MySQL:ValueGenerationStrategy", MySQLValueGenerationStrategy.IdentityColumn),
                    name = table.Column<string>(type: "varchar(200)", maxLength: 200, nullable: false, comment: "群聊名称"),
                    describe = table.Column<string>(type: "varchar(500)", maxLength: 500, nullable: true, comment: "群聊描述"),
                    icon = table.Column<string>(type: "varchar(500)", maxLength: 500, nullable: true, comment: "群聊图标"),
                    max_rounds = table.Column<int>(type: "int", nullable: false, defaultValue: 6, comment: "最大发言轮数"),
                    is_system = table.Column<ulong>(type: "bit", nullable: false, defaultValue: 0ul, comment: "是否系统预置"),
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
                    table.PrimaryKey("PK_t_a_i_group_chats", x => x.id);
                    table.ForeignKey(
                        name: "FK_t_a_i_group_chats_t_user_create_user_id",
                        column: x => x.create_user_id,
                        principalTable: "t_user",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_t_a_i_group_chats_t_user_delete_user_id",
                        column: x => x.delete_user_id,
                        principalTable: "t_user",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_t_a_i_group_chats_t_user_update_user_id",
                        column: x => x.update_user_id,
                        principalTable: "t_user",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                },
                comment: "智能体群聊配置")
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "t_a_i_group_chat_members",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false, comment: "主键标识ID")
                        .Annotation("MySQL:ValueGenerationStrategy", MySQLValueGenerationStrategy.IdentityColumn),
                    group_chat_id = table.Column<long>(type: "bigint", nullable: false, comment: "所属群聊Id"),
                    app_id = table.Column<long>(type: "bigint", nullable: false, comment: "参与的智能体Id"),
                    priority = table.Column<int>(type: "int", nullable: false, defaultValue: 0, comment: "发言优先级，数值越小越先发言"),
                    is_terminator = table.Column<ulong>(type: "bit", nullable: false, defaultValue: 0ul, comment: "是否终结者，最后汇总发言并终止群聊"),
                    role_prompt = table.Column<string>(type: "varchar(2000)", maxLength: 2000, nullable: true, comment: "成员群聊角色提示词"),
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
                    table.PrimaryKey("PK_t_a_i_group_chat_members", x => x.id);
                    table.ForeignKey(
                        name: "FK_t_a_i_group_chat_members_t_a_i_apps_app_id",
                        column: x => x.app_id,
                        principalTable: "t_a_i_apps",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_t_a_i_group_chat_members_t_a_i_group_chats_group_chat_id",
                        column: x => x.group_chat_id,
                        principalTable: "t_a_i_group_chats",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_t_a_i_group_chat_members_t_user_create_user_id",
                        column: x => x.create_user_id,
                        principalTable: "t_user",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_t_a_i_group_chat_members_t_user_delete_user_id",
                        column: x => x.delete_user_id,
                        principalTable: "t_user",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_t_a_i_group_chat_members_t_user_update_user_id",
                        column: x => x.update_user_id,
                        principalTable: "t_user",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                },
                comment: "智能体群聊成员")
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.InsertData(
                table: "t_permission",
                columns: new[] { "id", "action", "action_name", "area", "area_name", "create_time", "create_user_id", "delete_time", "delete_user_id", "full_name", "http_method", "icon", "is_delete", "is_manual", "module", "module_name", "permission_type", "seq", "tenant_id", "update_user_id", "updated_time" },
                values: new object[] { "1000/Menu/AIManagement/AIGroupChatManagement", "AIGroupChatManagement", "智能体群聊管理", "Menu", "菜单", new DateTime(2020, 1, 1, 0, 0, 1, 0, DateTimeKind.Unspecified), 4514140314251222771L, null, null, "菜单/AI管理/智能体群聊管理", null, null, 0ul, 1ul, "AIManagement", "AI管理", 1, null, 1000, null, null });

            migrationBuilder.CreateIndex(
                name: "IX_t_a_i_chats_group_chat_id",
                table: "t_a_i_chats",
                column: "group_chat_id");

            migrationBuilder.CreateIndex(
                name: "IX_t_a_i_chat_historys_author_app_id",
                table: "t_a_i_chat_historys",
                column: "author_app_id");

            migrationBuilder.CreateIndex(
                name: "IX_t_a_i_group_chat_members_app_id",
                table: "t_a_i_group_chat_members",
                column: "app_id");

            migrationBuilder.CreateIndex(
                name: "IX_t_a_i_group_chat_members_create_time",
                table: "t_a_i_group_chat_members",
                column: "create_time");

            migrationBuilder.CreateIndex(
                name: "IX_t_a_i_group_chat_members_create_user_id",
                table: "t_a_i_group_chat_members",
                column: "create_user_id");

            migrationBuilder.CreateIndex(
                name: "IX_t_a_i_group_chat_members_delete_time",
                table: "t_a_i_group_chat_members",
                column: "delete_time");

            migrationBuilder.CreateIndex(
                name: "IX_t_a_i_group_chat_members_delete_user_id",
                table: "t_a_i_group_chat_members",
                column: "delete_user_id");

            migrationBuilder.CreateIndex(
                name: "IX_t_a_i_group_chat_members_group_chat_id",
                table: "t_a_i_group_chat_members",
                column: "group_chat_id");

            migrationBuilder.CreateIndex(
                name: "IX_t_a_i_group_chat_members_tenant_id",
                table: "t_a_i_group_chat_members",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_t_a_i_group_chat_members_update_time",
                table: "t_a_i_group_chat_members",
                column: "update_time");

            migrationBuilder.CreateIndex(
                name: "IX_t_a_i_group_chat_members_update_user_id",
                table: "t_a_i_group_chat_members",
                column: "update_user_id");

            migrationBuilder.CreateIndex(
                name: "IX_t_a_i_group_chats_create_time",
                table: "t_a_i_group_chats",
                column: "create_time");

            migrationBuilder.CreateIndex(
                name: "IX_t_a_i_group_chats_create_user_id",
                table: "t_a_i_group_chats",
                column: "create_user_id");

            migrationBuilder.CreateIndex(
                name: "IX_t_a_i_group_chats_delete_time",
                table: "t_a_i_group_chats",
                column: "delete_time");

            migrationBuilder.CreateIndex(
                name: "IX_t_a_i_group_chats_delete_user_id",
                table: "t_a_i_group_chats",
                column: "delete_user_id");

            migrationBuilder.CreateIndex(
                name: "IX_t_a_i_group_chats_tenant_id",
                table: "t_a_i_group_chats",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_t_a_i_group_chats_update_time",
                table: "t_a_i_group_chats",
                column: "update_time");

            migrationBuilder.CreateIndex(
                name: "IX_t_a_i_group_chats_update_user_id",
                table: "t_a_i_group_chats",
                column: "update_user_id");

            migrationBuilder.AddForeignKey(
                name: "FK_t_a_i_chat_historys_t_a_i_apps_author_app_id",
                table: "t_a_i_chat_historys",
                column: "author_app_id",
                principalTable: "t_a_i_apps",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_t_a_i_chats_t_a_i_group_chats_group_chat_id",
                table: "t_a_i_chats",
                column: "group_chat_id",
                principalTable: "t_a_i_group_chats",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_t_a_i_chat_historys_t_a_i_apps_author_app_id",
                table: "t_a_i_chat_historys");

            migrationBuilder.DropForeignKey(
                name: "FK_t_a_i_chats_t_a_i_group_chats_group_chat_id",
                table: "t_a_i_chats");

            migrationBuilder.DropTable(
                name: "t_a_i_group_chat_members");

            migrationBuilder.DropTable(
                name: "t_a_i_group_chats");

            migrationBuilder.DropIndex(
                name: "IX_t_a_i_chats_group_chat_id",
                table: "t_a_i_chats");

            migrationBuilder.DropIndex(
                name: "IX_t_a_i_chat_historys_author_app_id",
                table: "t_a_i_chat_historys");

            migrationBuilder.DeleteData(
                table: "t_permission",
                keyColumn: "id",
                keyValue: "1000/Menu/AIManagement/AIGroupChatManagement");

            migrationBuilder.DropColumn(
                name: "group_chat_id",
                table: "t_a_i_chats");

            migrationBuilder.DropColumn(
                name: "author_app_id",
                table: "t_a_i_chat_historys");

            migrationBuilder.DropColumn(
                name: "author_name",
                table: "t_a_i_chat_historys");
        }
    }
}
