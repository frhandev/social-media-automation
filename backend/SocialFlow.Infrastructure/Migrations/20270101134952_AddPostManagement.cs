using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SocialFlow.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddPostManagement : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Posts",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    workspace_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_by_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    media_asset_id = table.Column<Guid>(type: "uuid", nullable: true),
                    title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    description = table.Column<string>(type: "character varying(5000)", maxLength: 5000, nullable: true),
                    workflow_status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    version = table.Column<long>(type: "bigint", nullable: false, defaultValue: 1L),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Posts", x => x.id);
                    table.UniqueConstraint("AK_Posts_workspace_id_id", x => new { x.workspace_id, x.id });
                    table.CheckConstraint("CK_Posts_Title_NotBlank", "length(trim(title)) > 0");
                    table.CheckConstraint("CK_Posts_Version_Positive", "version >= 1");
                    table.CheckConstraint("CK_Posts_WorkflowStatus", "workflow_status IN ('draft', 'ready')");
                    table.ForeignKey(
                        name: "FK_Posts_AspNetUsers_created_by_user_id",
                        column: x => x.created_by_user_id,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Posts_MediaAssets_workspace_id_media_asset_id",
                        columns: x => new { x.workspace_id, x.media_asset_id },
                        principalTable: "MediaAssets",
                        principalColumns: new[] { "workspace_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Posts_Workspaces_workspace_id",
                        column: x => x.workspace_id,
                        principalTable: "Workspaces",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PostPlatformContents",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    workspace_id = table.Column<Guid>(type: "uuid", nullable: false),
                    post_id = table.Column<Guid>(type: "uuid", nullable: false),
                    platform = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    body = table.Column<string>(type: "character varying(5000)", maxLength: 5000, nullable: false),
                    tags = table.Column<string[]>(type: "text[]", nullable: false),
                    call_to_action = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PostPlatformContents", x => x.id);
                    table.CheckConstraint("CK_PostPlatformContents_Platform", "platform IN ('youtube', 'tiktok', 'instagram')");
                    table.ForeignKey(
                        name: "FK_PostPlatformContents_Posts_workspace_id_post_id",
                        columns: x => new { x.workspace_id, x.post_id },
                        principalTable: "Posts",
                        principalColumns: new[] { "workspace_id", "id" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_PostPlatformContents_post_id_platform",
                table: "PostPlatformContents",
                columns: new[] { "post_id", "platform" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PostPlatformContents_workspace_id_post_id",
                table: "PostPlatformContents",
                columns: new[] { "workspace_id", "post_id" });

            migrationBuilder.CreateIndex(
                name: "IX_Posts_created_by_user_id",
                table: "Posts",
                column: "created_by_user_id");

            migrationBuilder.CreateIndex(
                name: "IX_Posts_workspace_id_created_at_id",
                table: "Posts",
                columns: new[] { "workspace_id", "created_at", "id" },
                descending: new[] { false, true, true });

            migrationBuilder.CreateIndex(
                name: "IX_Posts_workspace_id_media_asset_id",
                table: "Posts",
                columns: new[] { "workspace_id", "media_asset_id" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PostPlatformContents");

            migrationBuilder.DropTable(
                name: "Posts");
        }
    }
}
