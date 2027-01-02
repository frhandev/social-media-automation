using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SocialFlow.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddYouTubeOAuthPersistence : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "OAuthStates",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    WorkspaceId = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    SessionId = table.Column<Guid>(type: "uuid", nullable: false),
                    Provider = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    StateHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    ProtectedCodeVerifier = table.Column<string>(type: "text", nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    ExpiresAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    ConsumedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OAuthStates", x => x.Id);
                    table.CheckConstraint("CK_OAuthStates_CodeVerifier", "\"ProtectedCodeVerifier\" IS NULL OR length(btrim(\"ProtectedCodeVerifier\")) > 0");
                    table.CheckConstraint("CK_OAuthStates_Consumption", "\"ConsumedAtUtc\" IS NULL OR (\"ConsumedAtUtc\" >= \"CreatedAtUtc\" AND \"ConsumedAtUtc\" < \"ExpiresAtUtc\")");
                    table.CheckConstraint("CK_OAuthStates_Expiration", "\"ExpiresAtUtc\" > \"CreatedAtUtc\" AND \"ExpiresAtUtc\" <= \"CreatedAtUtc\" + interval '10 minutes'");
                    table.CheckConstraint("CK_OAuthStates_Provider", "\"Provider\" = 'youtube'");
                    table.CheckConstraint("CK_OAuthStates_StateHash", "\"StateHash\" ~ '^[0-9A-F]{64}$'");
                    table.ForeignKey(
                        name: "FK_OAuthStates_AuthenticationSessions_SessionId_UserId",
                        columns: x => new { x.SessionId, x.UserId },
                        principalTable: "AuthenticationSessions",
                        principalColumns: new[] { "SessionId", "UserId" },
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_OAuthStates_Workspaces_WorkspaceId",
                        column: x => x.WorkspaceId,
                        principalTable: "Workspaces",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "SocialAccounts",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    WorkspaceId = table.Column<Guid>(type: "uuid", nullable: false),
                    Provider = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    ProviderAccountId = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    DisplayName = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    Status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    GrantedScopes = table.Column<string>(type: "character varying(4096)", maxLength: 4096, nullable: false),
                    LastVerifiedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SocialAccounts", x => x.Id);
                    table.UniqueConstraint("AK_SocialAccounts_Id_WorkspaceId", x => new { x.Id, x.WorkspaceId });
                    table.CheckConstraint("CK_SocialAccounts_DisplayName", "length(btrim(\"DisplayName\")) > 0");
                    table.CheckConstraint("CK_SocialAccounts_GrantedScopes", "length(btrim(\"GrantedScopes\")) > 0");
                    table.CheckConstraint("CK_SocialAccounts_Provider", "\"Provider\" = 'youtube'");
                    table.CheckConstraint("CK_SocialAccounts_ProviderAccountId", "length(btrim(\"ProviderAccountId\")) > 0 AND \"ProviderAccountId\" = btrim(\"ProviderAccountId\")");
                    table.CheckConstraint("CK_SocialAccounts_Status", "\"Status\" IN ('connected', 'expired', 'error')");
                    table.CheckConstraint("CK_SocialAccounts_Timestamps", "\"UpdatedAtUtc\" >= \"CreatedAtUtc\"");
                    table.ForeignKey(
                        name: "FK_SocialAccounts_Workspaces_WorkspaceId",
                        column: x => x.WorkspaceId,
                        principalTable: "Workspaces",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "TokenCredentials",
                columns: table => new
                {
                    SocialAccountId = table.Column<Guid>(type: "uuid", nullable: false),
                    WorkspaceId = table.Column<Guid>(type: "uuid", nullable: false),
                    ProtectedAccessToken = table.Column<string>(type: "text", nullable: false),
                    ProtectedRefreshToken = table.Column<string>(type: "text", nullable: false),
                    AccessTokenExpiresAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TokenCredentials", x => x.SocialAccountId);
                    table.CheckConstraint("CK_TokenCredentials_AccessToken", "length(btrim(\"ProtectedAccessToken\")) > 0");
                    table.CheckConstraint("CK_TokenCredentials_RefreshToken", "length(btrim(\"ProtectedRefreshToken\")) > 0");
                    table.ForeignKey(
                        name: "FK_TokenCredentials_SocialAccounts_SocialAccountId_WorkspaceId",
                        columns: x => new { x.SocialAccountId, x.WorkspaceId },
                        principalTable: "SocialAccounts",
                        principalColumns: new[] { "Id", "WorkspaceId" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_OAuthStates_ExpiresAtUtc",
                table: "OAuthStates",
                column: "ExpiresAtUtc");

            migrationBuilder.CreateIndex(
                name: "IX_OAuthStates_SessionId_UserId",
                table: "OAuthStates",
                columns: new[] { "SessionId", "UserId" });

            migrationBuilder.CreateIndex(
                name: "IX_OAuthStates_WorkspaceId",
                table: "OAuthStates",
                column: "WorkspaceId");

            migrationBuilder.CreateIndex(
                name: "UX_OAuthStates_StateHash",
                table: "OAuthStates",
                column: "StateHash",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_SocialAccounts_Workspace_Provider_Account",
                table: "SocialAccounts",
                columns: new[] { "WorkspaceId", "Provider", "ProviderAccountId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TokenCredentials_SocialAccountId_WorkspaceId",
                table: "TokenCredentials",
                columns: new[] { "SocialAccountId", "WorkspaceId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "OAuthStates");

            migrationBuilder.DropTable(
                name: "TokenCredentials");

            migrationBuilder.DropTable(
                name: "SocialAccounts");
        }
    }
}
