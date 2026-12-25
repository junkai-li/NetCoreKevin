using System;
using Microsoft.EntityFrameworkCore.Migrations;
using MySql.EntityFrameworkCore.Metadata;

#nullable disable

namespace Kevin.EntityFrameworkCore.Migrations
{
    /// <inheritdoc />
    public partial class AddAIGroupChatsBindId : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "t_a_i_group_chats_bind_id",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false, comment: "主键标识ID")
                        .Annotation("MySQL:ValueGenerationStrategy", MySQLValueGenerationStrategy.IdentityColumn),
                    t_a_i_group_chats_id = table.Column<long>(type: "bigint", nullable: false, comment: "TAIGroupChatsId"),
                    bind_id = table.Column<string>(type: "varchar(100)", maxLength: 100, nullable: false, comment: " 关联Id  （TUser Id）  TRole Id"),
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
                    table.PrimaryKey("PK_t_a_i_group_chats_bind_id", x => x.id);
                    table.ForeignKey(
                        name: "FK_t_a_i_group_chats_bind_id_t_a_i_group_chats_t_a_i_group_chat~",
                        column: x => x.t_a_i_group_chats_id,
                        principalTable: "t_a_i_group_chats",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_t_a_i_group_chats_bind_id_t_user_create_user_id",
                        column: x => x.create_user_id,
                        principalTable: "t_user",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_t_a_i_group_chats_bind_id_t_user_delete_user_id",
                        column: x => x.delete_user_id,
                        principalTable: "t_user",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_t_a_i_group_chats_bind_id_t_user_update_user_id",
                        column: x => x.update_user_id,
                        principalTable: "t_user",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                },
                comment: "智能体群聊用户角色授权绑定")
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_t_a_i_group_chats_bind_id_create_time",
                table: "t_a_i_group_chats_bind_id",
                column: "create_time");

            migrationBuilder.CreateIndex(
                name: "IX_t_a_i_group_chats_bind_id_create_user_id",
                table: "t_a_i_group_chats_bind_id",
                column: "create_user_id");

            migrationBuilder.CreateIndex(
                name: "IX_t_a_i_group_chats_bind_id_delete_time",
                table: "t_a_i_group_chats_bind_id",
                column: "delete_time");

            migrationBuilder.CreateIndex(
                name: "IX_t_a_i_group_chats_bind_id_delete_user_id",
                table: "t_a_i_group_chats_bind_id",
                column: "delete_user_id");

            migrationBuilder.CreateIndex(
                name: "IX_t_a_i_group_chats_bind_id_t_a_i_group_chats_id",
                table: "t_a_i_group_chats_bind_id",
                column: "t_a_i_group_chats_id");

            migrationBuilder.CreateIndex(
                name: "IX_t_a_i_group_chats_bind_id_tenant_id",
                table: "t_a_i_group_chats_bind_id",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_t_a_i_group_chats_bind_id_update_time",
                table: "t_a_i_group_chats_bind_id",
                column: "update_time");

            migrationBuilder.CreateIndex(
                name: "IX_t_a_i_group_chats_bind_id_update_user_id",
                table: "t_a_i_group_chats_bind_id",
                column: "update_user_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "t_a_i_group_chats_bind_id");
        }
    }
}
