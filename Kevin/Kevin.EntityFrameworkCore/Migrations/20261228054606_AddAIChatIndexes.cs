using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Kevin.EntityFrameworkCore.Migrations
{
    /// <inheritdoc />
    public partial class AddAIChatIndexes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "IX_TAIChatPlanTodo_Chat_Todo",
                table: "t_a_i_chat_plan_todo",
                columns: new[] { "a_i_chats_id", "todo_id" });

            migrationBuilder.CreateIndex(
                name: "IX_TAIChatHistorysBindLog_History",
                table: "t_a_i_chat_historys_bind_log",
                column: "a_i_chat_historys_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_TAIChatPlanTodo_Chat_Todo",
                table: "t_a_i_chat_plan_todo");

            migrationBuilder.DropIndex(
                name: "IX_TAIChatHistorysBindLog_History",
                table: "t_a_i_chat_historys_bind_log");
        }
    }
}
