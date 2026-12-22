using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Kevin.EntityFrameworkCore.Migrations
{
    /// <inheritdoc />
    public partial class AddNullableAppIdOnAIChats : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<long>(
                name: "app_id",
                table: "t_a_i_chats",
                type: "bigint",
                nullable: true,
                comment: "应用ID",
                oldClrType: typeof(long),
                oldType: "bigint",
                oldComment: "应用ID");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<long>(
                name: "app_id",
                table: "t_a_i_chats",
                type: "bigint",
                nullable: false,
                defaultValue: 0L,
                comment: "应用ID",
                oldClrType: typeof(long),
                oldType: "bigint",
                oldNullable: true,
                oldComment: "应用ID");
        }
    }
}
