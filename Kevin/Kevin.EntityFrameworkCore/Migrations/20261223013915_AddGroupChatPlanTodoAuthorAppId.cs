using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Kevin.EntityFrameworkCore.Migrations
{
    /// <inheritdoc />
    public partial class AddGroupChatPlanTodoAuthorAppId : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<long>(
                name: "author_app_id",
                table: "t_a_i_chat_plan_todo",
                type: "bigint",
                nullable: true,
                comment: "待办归属智能体Id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "author_app_id",
                table: "t_a_i_chat_plan_todo");
        }
    }
}
