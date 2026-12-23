using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Kevin.EntityFrameworkCore.Migrations
{
    /// <inheritdoc />
    public partial class AddGroupChatIsGroupFinal : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<ulong>(
                name: "is_group_final",
                table: "t_a_i_chat_historys",
                type: "bit",
                nullable: false,
                defaultValue: 0ul,
                comment: "是否群聊总结发言");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "is_group_final",
                table: "t_a_i_chat_historys");
        }
    }
}
