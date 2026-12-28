using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Kevin.EntityFrameworkCore.Migrations
{
    /// <inheritdoc />
    public partial class LimitModelNameLengthAndAddIndex : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "model_name",
                table: "t_a_i_models",
                type: "varchar(50)",
                maxLength: 50,
                nullable: false,
                comment: "模型名称",
                oldClrType: typeof(string),
                oldType: "longtext",
                oldComment: "模型名称");

            migrationBuilder.AlterColumn<string>(
                name: "model_name",
                table: "t_a_i_chat_historys",
                type: "varchar(50)",
                maxLength: 50,
                nullable: true,
                comment: "本轮回复使用的模型名称",
                oldClrType: typeof(string),
                oldType: "varchar(200)",
                oldMaxLength: 200,
                oldNullable: true,
                oldComment: "本轮回复使用的模型名称");

            migrationBuilder.CreateIndex(
                name: "IX_t_a_i_chat_historys_model_name",
                table: "t_a_i_chat_historys",
                column: "model_name");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_t_a_i_chat_historys_model_name",
                table: "t_a_i_chat_historys");

            migrationBuilder.AlterColumn<string>(
                name: "model_name",
                table: "t_a_i_models",
                type: "longtext",
                nullable: false,
                comment: "模型名称",
                oldClrType: typeof(string),
                oldType: "varchar(50)",
                oldMaxLength: 50,
                oldComment: "模型名称");

            migrationBuilder.AlterColumn<string>(
                name: "model_name",
                table: "t_a_i_chat_historys",
                type: "varchar(200)",
                maxLength: 200,
                nullable: true,
                comment: "本轮回复使用的模型名称",
                oldClrType: typeof(string),
                oldType: "varchar(50)",
                oldMaxLength: 50,
                oldNullable: true,
                oldComment: "本轮回复使用的模型名称");
        }
    }
}
