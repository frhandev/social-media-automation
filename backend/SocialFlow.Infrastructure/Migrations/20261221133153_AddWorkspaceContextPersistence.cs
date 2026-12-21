using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SocialFlow.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddWorkspaceContextPersistence : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "AuthenticationSessions",
                columns: table => new
                {
                    SessionId = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    IssuedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    ExpiresAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    RevokedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AuthenticationSessions", x => x.SessionId);
                    table.UniqueConstraint("AK_AuthenticationSessions_SessionId_UserId", x => new { x.SessionId, x.UserId });
                    table.CheckConstraint("CK_AuthenticationSessions_Expiration", "\"ExpiresAtUtc\" > \"IssuedAtUtc\"");
                    table.CheckConstraint("CK_AuthenticationSessions_Revocation", "\"RevokedAtUtc\" IS NULL OR \"RevokedAtUtc\" >= \"IssuedAtUtc\"");
                    table.ForeignKey(
                        name: "FK_AuthenticationSessions_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "WorkspaceContexts",
                columns: table => new
                {
                    SessionId = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    WorkspaceId = table.Column<Guid>(type: "uuid", nullable: true),
                    ContextVersion = table.Column<long>(type: "bigint", nullable: false, defaultValue: 0L),
                    IssuedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    ExpiresAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    RetiredAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorkspaceContexts", x => x.SessionId);
                    table.CheckConstraint("CK_WorkspaceContexts_Expiration", "\"ExpiresAtUtc\" > \"IssuedAtUtc\"");
                    table.CheckConstraint("CK_WorkspaceContexts_InitialState", "\"ContextVersion\" <> 0 OR \"WorkspaceId\" IS NULL");
                    table.CheckConstraint("CK_WorkspaceContexts_Retirement", "\"RetiredAtUtc\" IS NULL OR \"RetiredAtUtc\" >= \"IssuedAtUtc\"");
                    table.CheckConstraint("CK_WorkspaceContexts_Version", "\"ContextVersion\" BETWEEN 0 AND 9007199254740991");
                    table.ForeignKey(
                        name: "FK_WorkspaceContexts_AuthenticationSessions_SessionId_UserId",
                        columns: x => new { x.SessionId, x.UserId },
                        principalTable: "AuthenticationSessions",
                        principalColumns: new[] { "SessionId", "UserId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WorkspaceContexts_Workspaces_WorkspaceId",
                        column: x => x.WorkspaceId,
                        principalTable: "Workspaces",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AuthenticationSessions_ExpiresAtUtc",
                table: "AuthenticationSessions",
                column: "ExpiresAtUtc");

            migrationBuilder.CreateIndex(
                name: "IX_AuthenticationSessions_UserId",
                table: "AuthenticationSessions",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_WorkspaceContexts_ExpiresAtUtc",
                table: "WorkspaceContexts",
                column: "ExpiresAtUtc");

            migrationBuilder.CreateIndex(
                name: "IX_WorkspaceContexts_SessionId_UserId",
                table: "WorkspaceContexts",
                columns: new[] { "SessionId", "UserId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_WorkspaceContexts_UserId",
                table: "WorkspaceContexts",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_WorkspaceContexts_WorkspaceId",
                table: "WorkspaceContexts",
                column: "WorkspaceId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "WorkspaceContexts");

            migrationBuilder.DropTable(
                name: "AuthenticationSessions");
        }
    }
}
