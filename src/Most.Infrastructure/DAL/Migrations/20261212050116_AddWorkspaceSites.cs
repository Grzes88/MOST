using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Most.Infrastructure.DAL.Migrations
{
    /// <inheritdoc />
    public partial class AddWorkspaceSites : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "workspace_sites",
                schema: "workspaces",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    workspace_id = table.Column<Guid>(type: "uuid", nullable: false),
                    display_name = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    tagline = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: true),
                    accent_color = table.Column<string>(type: "character varying(7)", maxLength: 7, nullable: false),
                    contact_email = table.Column<string>(type: "character varying(254)", maxLength: 254, nullable: true),
                    youtube_url = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    instagram_url = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    facebook_url = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    tiktok_url = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    pinterest_url = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    about = table.Column<string>(type: "character varying(20000)", maxLength: 20000, nullable: true),
                    privacy_policy = table.Column<string>(type: "character varying(40000)", maxLength: 40000, nullable: true),
                    domain = table.Column<string>(type: "character varying(253)", maxLength: 253, nullable: true),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_workspace_sites", x => x.id);
                    table.ForeignKey(
                        name: "fk_workspace_sites_workspaces_workspace_id",
                        column: x => x.workspace_id,
                        principalSchema: "workspaces",
                        principalTable: "workspaces",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_workspace_sites_domain",
                schema: "workspaces",
                table: "workspace_sites",
                column: "domain",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_workspace_sites_workspace_id",
                schema: "workspaces",
                table: "workspace_sites",
                column: "workspace_id",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "workspace_sites",
                schema: "workspaces");
        }
    }
}
