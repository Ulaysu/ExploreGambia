using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ExploreGambia.API.Migrations
{
    /// <inheritdoc />
    public partial class AddOrphanedPrivateDocumentRecovery : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "OrphanedPrivateDocuments",
                columns: table => new
                {
                    OrphanedPrivateDocumentId = table.Column<Guid>(type: "uuid", nullable: false),
                    StorageKey = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CleanupAttempts = table.Column<int>(type: "integer", nullable: false),
                    LastCleanupAttemptAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    LastCleanupErrorType = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OrphanedPrivateDocuments", x => x.OrphanedPrivateDocumentId);
                });

            migrationBuilder.CreateIndex(
                name: "IX_OrphanedPrivateDocuments_LastCleanupAttemptAt",
                table: "OrphanedPrivateDocuments",
                column: "LastCleanupAttemptAt");

            migrationBuilder.CreateIndex(
                name: "IX_OrphanedPrivateDocuments_StorageKey",
                table: "OrphanedPrivateDocuments",
                column: "StorageKey",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "OrphanedPrivateDocuments");
        }
    }
}
