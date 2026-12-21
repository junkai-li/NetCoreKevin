using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Kevin.EntityFrameworkCore.Migrations
{
    /// <inheritdoc />
    public partial class AddUserAIPreferenceIdentity : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "a_i_identity",
                table: "t_user_info",
                type: "varchar(2000)",
                maxLength: 2000,
                nullable: true,
                comment: "AI 身份设定");

            migrationBuilder.AddColumn<string>(
                name: "a_i_preference",
                table: "t_user_info",
                type: "varchar(2000)",
                maxLength: 2000,
                nullable: true,
                comment: "AI 用户偏好");

            migrationBuilder.UpdateData(
                table: "t_user_info",
                keyColumn: "id",
                keyValue: 4514140314251221771L,
                columns: new[] { "a_i_identity", "a_i_preference" },
                values: new object[] { null, null });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "a_i_identity",
                table: "t_user_info");

            migrationBuilder.DropColumn(
                name: "a_i_preference",
                table: "t_user_info");
        }
    }
}
