using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SocialFlow.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class FixAuthenticationSessionDeleteBehavior : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_AuthenticationSessions_AspNetUsers_UserId",
                table: "AuthenticationSessions");

            migrationBuilder.DropForeignKey(
                name: "FK_WorkspaceContexts_AuthenticationSessions_SessionId_UserId",
                table: "WorkspaceContexts");

            migrationBuilder.AddForeignKey(
                name: "FK_AuthenticationSessions_AspNetUsers_UserId",
                table: "AuthenticationSessions",
                column: "UserId",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_WorkspaceContexts_AuthenticationSessions_SessionId_UserId",
                table: "WorkspaceContexts",
                columns: new[] { "SessionId", "UserId" },
                principalTable: "AuthenticationSessions",
                principalColumns: new[] { "SessionId", "UserId" },
                onDelete: ReferentialAction.Cascade);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_AuthenticationSessions_AspNetUsers_UserId",
                table: "AuthenticationSessions");

            migrationBuilder.DropForeignKey(
                name: "FK_WorkspaceContexts_AuthenticationSessions_SessionId_UserId",
                table: "WorkspaceContexts");

            migrationBuilder.AddForeignKey(
                name: "FK_AuthenticationSessions_AspNetUsers_UserId",
                table: "AuthenticationSessions",
                column: "UserId",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_WorkspaceContexts_AuthenticationSessions_SessionId_UserId",
                table: "WorkspaceContexts",
                columns: new[] { "SessionId", "UserId" },
                principalTable: "AuthenticationSessions",
                principalColumns: new[] { "SessionId", "UserId" },
                onDelete: ReferentialAction.Restrict);
        }
    }
}
