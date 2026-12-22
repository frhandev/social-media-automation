using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SocialFlow.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddMediaFoundation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "MediaAssets",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    workspace_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_by_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    original_filename = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    storage_key = table.Column<string>(type: "character varying(65)", maxLength: 65, nullable: false),
                    media_type = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    mime_type = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    size_bytes = table.Column<long>(type: "bigint", nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MediaAssets", x => x.id);
                    table.UniqueConstraint("AK_MediaAssets_workspace_id_id", x => new { x.workspace_id, x.id });
                    table.CheckConstraint("CK_MediaAssets_MediaType", "media_type IN ('image', 'video')");
                    table.CheckConstraint("CK_MediaAssets_MimeType", "length(trim(mime_type)) > 0");
                    table.CheckConstraint("CK_MediaAssets_OriginalFileName", "length(trim(original_filename)) > 0");
                    table.CheckConstraint("CK_MediaAssets_SizeBytes", "size_bytes > 0 AND size_bytes <= 104857600");
                    table.CheckConstraint("CK_MediaAssets_StorageKey", "storage_key =\r\nreplace(workspace_id::text, '-', '')\r\n|| '/' ||\r\nreplace(id::text, '-', '')");
                    table.ForeignKey(
                        name: "FK_MediaAssets_AspNetUsers_created_by_user_id",
                        column: x => x.created_by_user_id,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MediaAssets_Workspaces_workspace_id",
                        column: x => x.workspace_id,
                        principalTable: "Workspaces",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_MediaAssets_created_by_user_id",
                table: "MediaAssets",
                column: "created_by_user_id");

            migrationBuilder.CreateIndex(
                name: "IX_MediaAssets_storage_key",
                table: "MediaAssets",
                column: "storage_key",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MediaAssets_workspace_id_created_at_id",
                table: "MediaAssets",
                columns: new[] { "workspace_id", "created_at", "id" },
                descending: new[] { false, true, true });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "MediaAssets");
        }
    }
}
