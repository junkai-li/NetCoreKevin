using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Kevin.EntityFrameworkCore.Migrations
{
    /// <inheritdoc />
    public partial class AddAITaskRangeStartEndTime : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "task_type",
                table: "t_a_i_task_config",
                type: "varchar(20)",
                maxLength: 20,
                nullable: false,
                comment: "任务类型：cron 周期性 / once 一次性 / range 日期区间",
                oldClrType: typeof(string),
                oldType: "varchar(20)",
                oldMaxLength: 20,
                oldComment: "任务类型：cron 周期性 / once 一次性");

            migrationBuilder.AddColumn<DateTime>(
                name: "end_time",
                table: "t_a_i_task_config",
                type: "datetime(6)",
                nullable: true,
                comment: "日期区间任务末次执行时间");

            migrationBuilder.AddColumn<DateTime>(
                name: "start_time",
                table: "t_a_i_task_config",
                type: "datetime(6)",
                nullable: true,
                comment: "日期区间任务首次执行时间");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "end_time",
                table: "t_a_i_task_config");

            migrationBuilder.DropColumn(
                name: "start_time",
                table: "t_a_i_task_config");

            migrationBuilder.AlterColumn<string>(
                name: "task_type",
                table: "t_a_i_task_config",
                type: "varchar(20)",
                maxLength: 20,
                nullable: false,
                comment: "任务类型：cron 周期性 / once 一次性",
                oldClrType: typeof(string),
                oldType: "varchar(20)",
                oldMaxLength: 20,
                oldComment: "任务类型：cron 周期性 / once 一次性 / range 日期区间");
        }
    }
}
