using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Kevin.EntityFrameworkCore.Migrations
{
    /// <inheritdoc />
    public partial class AddRoleMonthlyTokenQuota : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<long>(
                name: "monthly_token_quota",
                table: "t_role",
                type: "bigint",
                nullable: false,
                defaultValue: 0L,
                comment: "每月AI Token额度（0表示沿用系统默认额度）");

            migrationBuilder.UpdateData(
                table: "t_role",
                keyColumn: "id",
                keyValue: 4514140354257222771L,
                column: "monthly_token_quota",
                value: 0L);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "monthly_token_quota",
                table: "t_role");
        }
    }
}
