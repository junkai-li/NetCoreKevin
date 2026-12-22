using System;
using Microsoft.EntityFrameworkCore.Migrations;
using MySql.EntityFrameworkCore.Metadata;

#nullable disable

namespace Kevin.EntityFrameworkCore.Migrations
{
    /// <inheritdoc />
    public partial class AddAITaskRunLog : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "t_a_i_task_run_log",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false, comment: "主键标识ID")
                        .Annotation("MySQL:ValueGenerationStrategy", MySQLValueGenerationStrategy.IdentityColumn),
                    user_id = table.Column<long>(type: "bigint", nullable: false, comment: "任务归属用户Id"),
                    task_config_id = table.Column<long>(type: "bigint", nullable: false, comment: "任务配置主键"),
                    task_name = table.Column<string>(type: "varchar(200)", maxLength: 200, nullable: false, comment: "执行时的任务名称快照"),
                    task_type = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false, comment: "任务类型"),
                    chat_id = table.Column<long>(type: "bigint", nullable: false, comment: "本次执行新建的隐藏对话ID"),
                    task_content = table.Column<string>(type: "longtext", nullable: false, comment: "本次执行的任务内容快照"),
                    status = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false, comment: "执行状态"),
                    result_content = table.Column<string>(type: "longtext", nullable: true, comment: "执行结果摘要"),
                    duration_seconds = table.Column<double>(type: "double", nullable: true, comment: "执行耗时（秒）"),
                    create_time = table.Column<DateTime>(type: "datetime(6)", nullable: false, comment: "创建时间"),
                    is_delete = table.Column<ulong>(type: "bit", nullable: false, comment: "是否删除"),
                    delete_time = table.Column<DateTime>(type: "datetime(6)", nullable: true, comment: "删除时间"),
                    row_version = table.Column<Guid>(type: "char(36)", nullable: true, comment: "行版本标记"),
                    xmin = table.Column<uint>(type: "int unsigned", nullable: false, comment: "行版本标记"),
                    tenant_id = table.Column<int>(type: "int", nullable: false, comment: "租户ID_Code")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_t_a_i_task_run_log", x => x.id);
                },
                comment: "AI 自动任务执行记录")
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_t_a_i_task_run_log_create_time",
                table: "t_a_i_task_run_log",
                column: "create_time");

            migrationBuilder.CreateIndex(
                name: "IX_t_a_i_task_run_log_delete_time",
                table: "t_a_i_task_run_log",
                column: "delete_time");

            migrationBuilder.CreateIndex(
                name: "IX_t_a_i_task_run_log_tenant_id",
                table: "t_a_i_task_run_log",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_t_a_i_task_run_log_user_id_task_config_id",
                table: "t_a_i_task_run_log",
                columns: new[] { "user_id", "task_config_id" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "t_a_i_task_run_log");
        }
    }
}
