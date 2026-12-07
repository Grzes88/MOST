using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Most.Infrastructure.DAL.Migrations
{
    /// <inheritdoc />
    public partial class AddMedia : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "cover_image_id",
                schema: "content",
                table: "content_items",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "media_assets",
                schema: "content",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    workspace_id = table.Column<Guid>(type: "uuid", nullable: false),
                    content_type = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    width = table.Column<int>(type: "integer", nullable: false),
                    height = table.Column<int>(type: "integer", nullable: false),
                    size_bytes = table.Column<long>(type: "bigint", nullable: false),
                    alt_text = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    blob_path = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_media_assets", x => x.id);
                    table.ForeignKey(
                        name: "fk_media_assets_workspaces_workspace_id",
                        column: x => x.workspace_id,
                        principalSchema: "workspaces",
                        principalTable: "workspaces",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_content_items_cover_image_id",
                schema: "content",
                table: "content_items",
                column: "cover_image_id");

            migrationBuilder.CreateIndex(
                name: "ix_media_assets_workspace_id_created_at",
                schema: "content",
                table: "media_assets",
                columns: new[] { "workspace_id", "created_at" });

            migrationBuilder.AddForeignKey(
                name: "fk_content_items_media_assets_cover_image_id",
                schema: "content",
                table: "content_items",
                column: "cover_image_id",
                principalSchema: "content",
                principalTable: "media_assets",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_content_items_media_assets_cover_image_id",
                schema: "content",
                table: "content_items");

            migrationBuilder.DropTable(
                name: "media_assets",
                schema: "content");

            migrationBuilder.DropIndex(
                name: "ix_content_items_cover_image_id",
                schema: "content",
                table: "content_items");

            migrationBuilder.DropColumn(
                name: "cover_image_id",
                schema: "content",
                table: "content_items");
        }
    }
}
