using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Kevin.EntityFrameworkCore.Migrations
{
    /// <inheritdoc />
    public partial class AddTokenPriceAndChatModelName : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "cached_input_price_per_million",
                table: "t_a_i_models",
                type: "decimal(18,6)",
                nullable: false,
                defaultValue: 0m,
                comment: "缓存命中输入Token单价（元/百万Token）");

            migrationBuilder.AddColumn<decimal>(
                name: "input_price_per_million",
                table: "t_a_i_models",
                type: "decimal(18,6)",
                nullable: false,
                defaultValue: 0m,
                comment: "输入Token单价（元/百万Token）");

            migrationBuilder.AddColumn<decimal>(
                name: "output_price_per_million",
                table: "t_a_i_models",
                type: "decimal(18,6)",
                nullable: false,
                defaultValue: 0m,
                comment: "输出Token单价（元/百万Token）");

            migrationBuilder.AddColumn<string>(
                name: "model_name",
                table: "t_a_i_chat_historys",
                type: "varchar(200)",
                maxLength: 200,
                nullable: true,
                comment: "本轮回复使用的模型名称");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "cached_input_price_per_million",
                table: "t_a_i_models");

            migrationBuilder.DropColumn(
                name: "input_price_per_million",
                table: "t_a_i_models");

            migrationBuilder.DropColumn(
                name: "output_price_per_million",
                table: "t_a_i_models");

            migrationBuilder.DropColumn(
                name: "model_name",
                table: "t_a_i_chat_historys");
        }
    }
}
