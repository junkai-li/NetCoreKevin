using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Kevin.EntityFrameworkCore.Migrations
{
    /// <inheritdoc />
    public partial class AddAIAgentMemoryVerifyStatus : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<ulong>(
                name: "is_resolved",
                table: "t_a_i_agent_memory",
                type: "bit",
                nullable: false,
                defaultValue: 0ul,
                comment: "是否已确认失效/已解决");

            migrationBuilder.AddColumn<DateTime>(
                name: "last_verified_time",
                table: "t_a_i_agent_memory",
                type: "datetime(6)",
                nullable: true,
                comment: "最近验证时间");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "is_resolved",
                table: "t_a_i_agent_memory");

            migrationBuilder.DropColumn(
                name: "last_verified_time",
                table: "t_a_i_agent_memory");
        }
    }
}
