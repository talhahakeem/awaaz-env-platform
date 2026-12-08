using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Awaaz.Web.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddAwarenessCampaigns : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "AwarenessCampaigns",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Title = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Content = table.Column<string>(type: "nvarchar(max)", maxLength: 12000, nullable: false),
                    Category = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    Language = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    StartsAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    EndsAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CoverStorageKey = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    CoverOriginalFileName = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: true),
                    CoverContentType = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    CoverFileSizeBytes = table.Column<long>(type: "bigint", nullable: true),
                    CreatedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PublishedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    PublishedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AwarenessCampaigns", x => x.Id);
                    table.CheckConstraint("CK_AwarenessCampaign_Category", "[Category] IN ('PlantationAndTreeConservation', 'NoisePollutionAwareness', 'EnvironmentalProtection', 'CommunityParticipation', 'GeneralEnvironmentalAwareness')");
                    table.CheckConstraint("CK_AwarenessCampaign_CoverMetadata", "([CoverStorageKey] IS NULL AND [CoverOriginalFileName] IS NULL AND [CoverContentType] IS NULL AND [CoverFileSizeBytes] IS NULL) OR ([CoverStorageKey] IS NOT NULL AND [CoverOriginalFileName] IS NOT NULL AND [CoverContentType] IS NOT NULL AND [CoverFileSizeBytes] IS NOT NULL AND [CoverFileSizeBytes] > 0)");
                    table.CheckConstraint("CK_AwarenessCampaign_DateOrder", "[EndsAtUtc] IS NULL OR [StartsAtUtc] IS NULL OR [EndsAtUtc] > [StartsAtUtc]");
                    table.CheckConstraint("CK_AwarenessCampaign_Language", "[Language] IN ('English', 'Urdu')");
                    table.CheckConstraint("CK_AwarenessCampaign_Status", "[Status] IN ('Draft', 'Published', 'Archived')");
                    table.ForeignKey(
                        name: "FK_AwarenessCampaigns_AspNetUsers_CreatedByUserId",
                        column: x => x.CreatedByUserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_AwarenessCampaigns_AspNetUsers_PublishedByUserId",
                        column: x => x.PublishedByUserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AwarenessCampaigns_CreatedByUserId",
                table: "AwarenessCampaigns",
                column: "CreatedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_AwarenessCampaigns_PublishedByUserId",
                table: "AwarenessCampaigns",
                column: "PublishedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_AwarenessCampaigns_Status_Category_StartsAtUtc",
                table: "AwarenessCampaigns",
                columns: new[] { "Status", "Category", "StartsAtUtc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AwarenessCampaigns");
        }
    }
}
