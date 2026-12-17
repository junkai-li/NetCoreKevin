using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Kevin.EntityFrameworkCore.Migrations
{
    /// <inheritdoc />
    public partial class RemoveAIChatHistorysContentAndAddMessageHistoryId : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "a_i_reasoning_content",
                table: "t_a_i_chat_historys");

            migrationBuilder.DropColumn(
                name: "a_i_tools_content",
                table: "t_a_i_chat_historys");

            migrationBuilder.AddColumn<long>(
                name: "a_i_chat_historys_id",
                table: "t_a_i_chat_message_store",
                type: "bigint",
                nullable: true,
                comment: "关联的聊天历史回复记录Id");

            migrationBuilder.CreateIndex(
                name: "IX_t_a_i_chat_message_store_a_i_chat_historys_id",
                table: "t_a_i_chat_message_store",
                column: "a_i_chat_historys_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_t_a_i_chat_message_store_a_i_chat_historys_id",
                table: "t_a_i_chat_message_store");

            migrationBuilder.DropColumn(
                name: "a_i_chat_historys_id",
                table: "t_a_i_chat_message_store");

            migrationBuilder.AddColumn<string>(
                name: "a_i_reasoning_content",
                table: "t_a_i_chat_historys",
                type: "longtext",
                nullable: true,
                comment: "思考过程");

            migrationBuilder.AddColumn<string>(
                name: "a_i_tools_content",
                table: "t_a_i_chat_historys",
                type: "longtext",
                nullable: true,
                comment: "AI工具调用过程");
        }
    }
}
