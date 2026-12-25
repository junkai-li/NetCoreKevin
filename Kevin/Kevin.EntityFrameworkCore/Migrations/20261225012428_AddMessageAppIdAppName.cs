using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Kevin.EntityFrameworkCore.Migrations
{
    /// <inheritdoc />
    public partial class AddMessageAppIdAppName : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<long>(
                name: "app_id",
                table: "t_message",
                type: "bigint",
                nullable: false,
                defaultValue: 0L,
                comment: "app_id");

            migrationBuilder.AddColumn<string>(
                name: "app_name",
                table: "t_message",
                type: "varchar(100)",
                maxLength: 100,
                nullable: false,
                defaultValue: "",
                comment: "app_name");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "app_id",
                table: "t_message");

            migrationBuilder.DropColumn(
                name: "app_name",
                table: "t_message");
        }
    }
}
