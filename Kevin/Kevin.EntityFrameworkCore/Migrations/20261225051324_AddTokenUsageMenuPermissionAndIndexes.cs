using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace Kevin.EntityFrameworkCore.Migrations
{
    /// <inheritdoc />
    public partial class AddTokenUsageMenuPermissionAndIndexes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // 注意：不删除旧的 IX_t_a_i_chat_historys_a_i_chats_id，MySQL 外键约束依赖该索引，删除会报 needed in a foreign key constraint
            migrationBuilder.InsertData(
                table: "t_permission",
                columns: new[] { "id", "action", "action_name", "area", "area_name", "create_time", "create_user_id", "delete_time", "delete_user_id", "full_name", "http_method", "icon", "is_delete", "is_manual", "module", "module_name", "permission_type", "seq", "tenant_id", "update_user_id", "updated_time" },
                values: new object[,]
                {
                    { "1000/Menu/AIManagement/AITokenUsage", "AITokenUsage", "Token消耗统计", "Menu", "菜单", new DateTime(2020, 1, 1, 0, 0, 1, 0, DateTimeKind.Unspecified), 4514140314251222771L, null, null, "菜单/AI管理/Token消耗统计", null, null, 0ul, 1ul, "AIManagement", "AI管理", 1, null, 1000, null, null },
                    { "1000/Menu/MyMenu/MyTokenUsage", "MyTokenUsage", "我的Token消耗", "Menu", "菜单", new DateTime(2020, 1, 1, 0, 0, 1, 0, DateTimeKind.Unspecified), 4514140314251222771L, null, null, "菜单/我的/我的Token消耗", null, null, 0ul, 1ul, "MyMenu", "我的", 1, null, 1000, null, null }
                });

            migrationBuilder.CreateIndex(
                name: "IX_TAIUserTokenUsage_Tenant_Time_User",
                table: "t_a_i_user_token_usage",
                columns: new[] { "tenant_id", "is_delete", "create_time", "user_id" });

            migrationBuilder.CreateIndex(
                name: "IX_TAIUserTokenUsage_Tenant_User_Time",
                table: "t_a_i_user_token_usage",
                columns: new[] { "tenant_id", "user_id", "is_delete", "create_time" });

            migrationBuilder.CreateIndex(
                name: "IX_TAIChatHistorys_Chat_IsSend_Id",
                table: "t_a_i_chat_historys",
                columns: new[] { "a_i_chats_id", "is_send", "id" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_TAIUserTokenUsage_Tenant_Time_User",
                table: "t_a_i_user_token_usage");

            migrationBuilder.DropIndex(
                name: "IX_TAIUserTokenUsage_Tenant_User_Time",
                table: "t_a_i_user_token_usage");

            migrationBuilder.DropIndex(
                name: "IX_TAIChatHistorys_Chat_IsSend_Id",
                table: "t_a_i_chat_historys");

            migrationBuilder.DeleteData(
                table: "t_permission",
                keyColumn: "id",
                keyValue: "1000/Menu/AIManagement/AITokenUsage");

            migrationBuilder.DeleteData(
                table: "t_permission",
                keyColumn: "id",
                keyValue: "1000/Menu/MyMenu/MyTokenUsage");
        }
    }
}
